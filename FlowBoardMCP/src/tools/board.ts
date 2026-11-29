import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import type { ApiClient } from "../api/client.js";

export function registerBoardTools(server: McpServer, api: ApiClient): void {
  server.tool(
    "get_board",
    "Returns the full FlowBoard including all columns and tasks with their IDs, titles, descriptions, priorities, and column assignments.",
    {},
    async () => ({
      content: [{ type: "text", text: JSON.stringify(await api.getBoard(), null, 2) }],
    })
  );

  server.tool(
    "get_board_summary",
    "Returns an AI-generated daily standup summary of the current FlowBoard state. Each call is a paid AI request that counts toward FlowBoard's shared daily AI limits — prefer get_board when you only need the data.",
    {},
    async () => ({
      content: [{ type: "text", text: (await api.getBoardSummary()).summary }],
    })
  );
}
