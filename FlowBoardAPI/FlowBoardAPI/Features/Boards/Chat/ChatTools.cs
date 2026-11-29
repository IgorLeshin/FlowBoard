using System.Text.Json;
using Anthropic.SDK.Common;

namespace FlowBoardAPI.Features.Boards.Chat;

/// <summary>Tool definitions exposed to Claude in the board chat. Execution lives in <see cref="ChatToolExecutor"/>.</summary>
public static class ChatTools
{
    public const string CreateTask = "create_task";
    public const string UpdateTask = "update_task";
    public const string MoveTask = "move_task";
    public const string ProposeTaskDeletion = "propose_task_deletion";
    public const string ProposeSubtasks = "propose_subtasks";
    public const string FindTasks = "find_tasks";
    public const string GetTask = "get_task";

    private static readonly string[] Priorities = ["Low", "Medium", "High", "Critical"];

    public static List<Tool> Build() =>
    [
        Define(CreateTask, "Creates a new task on the board right away and returns its ID.", new
        {
            type = "object",
            properties = new
            {
                title       = new { type = "string", description = "Task title" },
                description = new { type = "string", description = "Task description (optional)" },
                priority    = new { type = "string", description = "Task priority (default Medium)", @enum = Priorities },
                columnId    = new { type = "integer", description = "ID of the column to add the task to" }
            },
            required = new[] { "title", "columnId" }
        }),

        Define(UpdateTask, "Changes an existing task's title, description and/or priority right away. Only supply the fields that should change.", new
        {
            type = "object",
            properties = new
            {
                taskId      = new { type = "integer", description = "Task ID" },
                title       = new { type = "string",  description = "New title (optional)" },
                description = new { type = "string",  description = "New description (optional)" },
                priority    = new { type = "string",  description = "New priority (optional)", @enum = Priorities }
            },
            required = new[] { "taskId" }
        }),

        Define(MoveTask, "Moves a task to a different column right away.", new
        {
            type = "object",
            properties = new
            {
                taskId         = new { type = "integer", description = "ID of the task to move" },
                targetColumnId = new { type = "integer", description = "ID of the target column" }
            },
            required = new[] { "taskId", "targetColumnId" }
        }),

        Define(ProposeTaskDeletion,
            $"Proposes deleting a task. Nothing is deleted until the user confirms in the UI. At most {AiLimits.MaxProposedDeletions} per message.", new
        {
            type = "object",
            properties = new
            {
                taskId = new { type = "integer", description = "ID of the task to delete" }
            },
            required = new[] { "taskId" }
        }),

        Define(ProposeSubtasks,
            $"Proposes subtasks for the user to confirm. Nothing is created until the user clicks Create. At most {AiLimits.MaxProposedSubtasks} per message.", new
        {
            type = "object",
            properties = new
            {
                subtasks = new
                {
                    type = "array",
                    description = "List of proposed subtasks",
                    items = new
                    {
                        type = "object",
                        properties = new
                        {
                            title       = new { type = "string", description = "Subtask title" },
                            description = new { type = "string", description = "Description (optional)" },
                            priority    = new { type = "string", description = "Priority (default Medium)", @enum = Priorities }
                        },
                        required = new[] { "title" }
                    }
                }
            },
            required = new[] { "subtasks" }
        }),

        Define(FindTasks,
            $"Searches the board's tasks by text in titles and descriptions and/or by column. Returns at most {AiLimits.FindTasksMaxResults} tasks plus the total number of matches. Provide query, columnId, or both.", new
        {
            type = "object",
            properties = new
            {
                query    = new { type = "string",  description = "Text to search for (optional)" },
                columnId = new { type = "integer", description = "Only return tasks in this column (optional)" }
            }
        }),

        Define(GetTask, "Returns one task in full: title, description, priority and column.", new
        {
            type = "object",
            properties = new
            {
                taskId = new { type = "integer", description = "Task ID" }
            },
            required = new[] { "taskId" }
        })
    ];

    private static Function Define(string name, string description, object schema)
        => new(name, description, JsonSerializer.SerializeToNode(schema)!);
}
