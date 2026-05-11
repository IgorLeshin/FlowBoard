import express, { type Request, type Response, type NextFunction } from "express";
import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { StreamableHTTPServerTransport } from "@modelcontextprotocol/sdk/server/streamableHttp.js";
import { SSEServerTransport } from "@modelcontextprotocol/sdk/server/sse.js";
import { createApiClient } from "./api/client.js";
import { registerBoardTools } from "./tools/board.js";
import { registerTaskTools } from "./tools/tasks.js";

const PORT = parseInt(process.env.PORT ?? "3000", 10);
const MCP_API_KEY = process.env.MCP_API_KEY;
const FLOWBOARD_API_URL = process.env.FLOWBOARD_API_URL;

if (!FLOWBOARD_API_URL) {
  console.error("ERROR: FLOWBOARD_API_URL environment variable is required");
  process.exit(1);
}

const app = express();
app.use(express.json());

function requireApiKey(req: Request, res: Response, next: NextFunction): void {
  if (MCP_API_KEY && req.headers["x-mcp-api-key"] !== MCP_API_KEY) {
    res.status(401).json({ error: "Unauthorized" });
    return;
  }
  next();
}

function buildServer(): McpServer {
  const server = new McpServer({ name: "FlowBoardMCP", version: "1.0.0" });
  const api = createApiClient(FLOWBOARD_API_URL!);
  registerBoardTools(server, api);
  registerTaskTools(server, api);
  return server;
}

// Active SSE sessions: sessionId → transport
const sseSessions = new Map<string, SSEServerTransport>();

// GET /mcp — SSE transport (Claude Desktop)
app.get("/mcp", requireApiKey, async (req: Request, res: Response) => {
  const transport = new SSEServerTransport("/mcp", res);
  const server = buildServer();

  sseSessions.set(transport.sessionId, transport);
  res.on("close", () => sseSessions.delete(transport.sessionId));

  await server.connect(transport);
  await transport.start();
});

// POST /mcp?sessionId=… — SSE message from client (Claude Desktop)
// POST /mcp               — Streamable HTTP (other MCP clients)
app.post("/mcp", requireApiKey, async (req: Request, res: Response) => {
  const sessionId = req.query.sessionId as string | undefined;

  if (sessionId) {
    const transport = sseSessions.get(sessionId);
    if (!transport) {
      res.status(400).json({ error: "Session not found" });
      return;
    }
    await transport.handlePostMessage(req, res, req.body);
    return;
  }

  // Stateless Streamable HTTP — one server per request
  const server = buildServer();
  const transport = new StreamableHTTPServerTransport({ sessionIdGenerator: undefined });
  res.on("close", () => transport.close());
  await server.connect(transport);
  await transport.handleRequest(req, res, req.body);
});

app.listen(PORT, () => {
  console.log(`FlowBoardMCP listening on port ${PORT}`);
  if (!MCP_API_KEY) {
    console.warn("WARN: MCP_API_KEY is not set — server is unauthenticated");
  }
});
