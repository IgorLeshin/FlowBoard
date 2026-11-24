import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import type { ApiClient } from "../api/client.js";

const PRIORITY = ["Low", "Medium", "High", "Critical"] as const;

// Must match BoardTextLimits on the API (title 200, description 2000 characters).

export function registerTaskTools(server: McpServer, api: ApiClient): void {
  server.tool(
    "create_task",
    "Creates a new task on the FlowBoard in the specified column.",
    {
      title: z.string().min(1).max(200).describe("Task title"),
      description: z.string().max(2000).optional().describe("Optional task description"),
      priority: z.enum(PRIORITY).default("Medium").describe("Task priority: Low, Medium, High, or Critical"),
      columnId: z.number().int().positive().describe("ID of the column to place the task in — use get_board to find column IDs"),
    },
    async ({ title, description, priority, columnId }) => ({
      content: [
        {
          type: "text",
          text: JSON.stringify(await api.createTask({ title, description, priority, columnId }), null, 2),
        },
      ],
    })
  );

  server.tool(
    "update_task",
    "Updates an existing task's title, description, and/or priority. All three fields (title, description, priority) are sent to the server — call get_board first to read current values for any field you do not intend to change.",
    {
      taskId: z.number().int().positive().describe("ID of the task to update"),
      title: z.string().min(1).max(200).describe("Task title (required — pass the existing value to keep it unchanged)"),
      description: z.string().max(2000).optional().describe("Task description (omit to clear)"),
      priority: z.enum(PRIORITY).default("Medium").describe("Task priority (required — pass the existing value to keep it unchanged)"),
    },
    async ({ taskId, title, description, priority }) => ({
      content: [
        {
          type: "text",
          text: JSON.stringify(await api.updateTask(taskId, { title, description, priority }), null, 2),
        },
      ],
    })
  );

  server.tool(
    "move_task",
    "Moves a task to a different column. Use get_board to find valid task IDs and column IDs.",
    {
      taskId: z.number().int().positive().describe("ID of the task to move"),
      targetColumnId: z.number().int().positive().describe("ID of the destination column"),
    },
    async ({ taskId, targetColumnId }) => ({
      content: [
        {
          type: "text",
          text: JSON.stringify(await api.moveTask(taskId, targetColumnId), null, 2),
        },
      ],
    })
  );

  server.tool(
    "delete_task",
    "Permanently deletes a task from the FlowBoard. This action cannot be undone.",
    {
      taskId: z.number().int().positive().describe("ID of the task to delete"),
    },
    async ({ taskId }) => {
      await api.deleteTask(taskId);
      return { content: [{ type: "text", text: `Task ${taskId} deleted successfully.` }] };
    }
  );
}
