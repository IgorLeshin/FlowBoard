import { createHash, timingSafeEqual } from "node:crypto";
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

// Fail closed: a missing key must not silently turn the network server into an open endpoint.
// Unauthenticated mode requires an explicit opt-in (local development only).
const ALLOW_UNAUTHENTICATED = process.env.MCP_ALLOW_UNAUTHENTICATED === "true";
if (!MCP_API_KEY && !ALLOW_UNAUTHENTICATED) {
  console.error(
    "ERROR: MCP_API_KEY environment variable is required. " +
      "Set MCP_ALLOW_UNAUTHENTICATED=true to run without authentication (local development only)."
  );
  process.exit(1);
}

// Compare SHA-256 digests so timingSafeEqual gets equal-length buffers and the key length is not leaked.
const sha256 = (value: string): Buffer => createHash("sha256").update(value, "utf8").digest();
const expectedKeyDigest = MCP_API_KEY ? sha256(MCP_API_KEY) : undefined;

const app = express();
app.use(express.json());

function requireApiKey(req: Request, res: Response, next: NextFunction): void {
  if (!expectedKeyDigest) {
    next(); // explicit MCP_ALLOW_UNAUTHENTICATED=true
    return;
  }
  const provided = req.headers["x-mcp-api-key"];
  if (typeof provided !== "string" || !timingSafeEqual(sha256(provided), expectedKeyDigest)) {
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
  if (!expectedKeyDigest) {
    console.warn("WARN: MCP_ALLOW_UNAUTHENTICATED=true — server is unauthenticated (local development only)");
  }
});
