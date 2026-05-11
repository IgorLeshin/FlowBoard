import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { StdioServerTransport } from "@modelcontextprotocol/sdk/server/stdio.js";
import { createApiClient } from "./api/client.js";
import { registerBoardTools } from "./tools/board.js";
import { registerTaskTools } from "./tools/tasks.js";

const FLOWBOARD_API_URL = process.env.FLOWBOARD_API_URL;
if (!FLOWBOARD_API_URL) {
  process.stderr.write("ERROR: FLOWBOARD_API_URL is required\n");
  process.exit(1);
}

const server = new McpServer({ name: "FlowBoardMCP", version: "1.0.0" });
const api = createApiClient(FLOWBOARD_API_URL);
registerBoardTools(server, api);
registerTaskTools(server, api);

const transport = new StdioServerTransport();
await server.connect(transport);
