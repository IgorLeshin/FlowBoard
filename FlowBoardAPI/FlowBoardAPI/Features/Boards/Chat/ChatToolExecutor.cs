using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlowBoardAPI.Data;
using FlowBoardAPI.Features.Tasks;
using FlowBoardAPI.Features.Tasks.CreateTask;
using FlowBoardAPI.Features.Tasks.MoveTask;
using FlowBoardAPI.Features.Tasks.PatchTask;
using FlowBoardAPI.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Boards.Chat;

public record ChatToolContext(int BoardId, int DefaultColumnId);

/// <param name="Text">Tool result sent back to the model.</param>
public record ToolOutcome(string Text, bool IsError);

/// <summary>
/// Runs the chat tools. Every task and column the model names is checked against the current board, every value it
/// shows the user (e.g. the title on a deletion card) is read from the database, and every call — successful or not —
/// is recorded in <see cref="ChatTurnState.Actions"/> so the UI can show what really happened.
/// </summary>
public class ChatToolExecutor(AppDbContext db, IMediator mediator)
{
    // Relaxed escaping keeps non-ASCII titles readable instead of \uXXXX sequences, which would multiply the token count.
    // The output only goes to the model, never into HTML.
    private static readonly JsonSerializerOptions ResultJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string BlankTitleError =
        "a task title cannot be cleared. To remove a task, use propose_task_deletion so the user can confirm.";
    private static readonly string BlankDescriptionError =
        "an existing description cannot be blanked out via update_task. To remove a task, use propose_task_deletion so the user can confirm.";

    public async Task<ToolOutcome> ExecuteAsync(string toolName, JsonNode? input, ChatToolContext ctx, ChatTurnState state, CancellationToken ct)
        => toolName switch
        {
            ChatTools.CreateTask          => await CreateTaskAsync(input, ctx, state, ct),
            ChatTools.UpdateTask          => await UpdateTaskAsync(input, ctx, state, ct),
            ChatTools.MoveTask            => await MoveTaskAsync(input, ctx, state, ct),
            ChatTools.ProposeTaskDeletion => await ProposeDeletionAsync(input, ctx, state, ct),
            ChatTools.ProposeSubtasks     => ProposeSubtasks(input, ctx, state),
            ChatTools.FindTasks           => await FindTasksAsync(input, ctx, state, ct),
            ChatTools.GetTask             => await GetTaskAsync(input, ctx, state, ct),
            _                             => Fail(state, toolName, null, $"unknown tool \"{toolName}\".")
        };

    private async Task<ToolOutcome> CreateTaskAsync(JsonNode? input, ChatToolContext ctx, ChatTurnState state, CancellationToken ct)
    {
        const string tool = ChatTools.CreateTask;

        var title = ToolInput.GetString(input, "title")?.Trim();
        if (string.IsNullOrWhiteSpace(title)) return Fail(state, tool, null, "task title is required.");

        var description = NullIfBlank(ToolInput.GetString(input, "description"));

        var priority = Priority.Medium;
        if (ToolInput.Has(input, "priority") && !PriorityParser.TryParse(ToolInput.GetString(input, "priority"), out priority))
            return Fail(state, tool, null, PriorityError());

        var columnId = ctx.DefaultColumnId;
        if (ToolInput.Has(input, "columnId") && !ToolInput.TryGetInt(input, "columnId", out columnId))
            return Fail(state, tool, null, "columnId must be an integer.");

        if (BoardTextLimits.Validate(title, description) is { } lengthError)
            return Fail(state, tool, null, lengthError);

        var columnName = await ColumnNameAsync(columnId, ctx.BoardId, ct);
        if (columnName is null) return Fail(state, tool, null, $"column {columnId} does not exist on this board.");

        var task = await mediator.Send(new CreateTaskCommand(title, description, priority.ToString(), columnId), ct);
        if (task is null) return Fail(state, tool, null, $"column {columnId} does not exist on this board.");

        return Ok(state, tool, task.Id, $"Created task #{task.Id} \"{task.Title}\" in {columnName}",
            Serialize(new { ok = true, task_id = task.Id, title = task.Title, column = columnName, priority = task.Priority }));
    }

    private async Task<ToolOutcome> UpdateTaskAsync(JsonNode? input, ChatToolContext ctx, ChatTurnState state, CancellationToken ct)
    {
        const string tool = ChatTools.UpdateTask;

        if (!ToolInput.TryGetInt(input, "taskId", out var taskId)) return Fail(state, tool, null, "taskId must be an integer.");
        var task = await FindTaskAsync(taskId, ctx.BoardId, ct);
        if (task is null) return Fail(state, tool, taskId, $"task #{taskId} does not exist on this board.");

        // Guardrail: update_task must not be weaponized as a no-confirmation "soft delete".
        // Deletion goes through propose_task_deletion, which requires explicit user confirmation.
        string? title = null;
        if (ToolInput.Has(input, "title"))
        {
            title = ToolInput.GetString(input, "title")?.Trim();
            if (string.IsNullOrWhiteSpace(title)) return Fail(state, tool, taskId, BlankTitleError);
        }

        string? description = null;
        if (ToolInput.Has(input, "description"))
        {
            description = NullIfBlank(ToolInput.GetString(input, "description"));
            if (description is null && !string.IsNullOrWhiteSpace(task.Description))
                return Fail(state, tool, taskId, BlankDescriptionError);
        }

        string? priority = null;
        if (ToolInput.Has(input, "priority"))
        {
            if (!PriorityParser.TryParse(ToolInput.GetString(input, "priority"), out var parsed))
                return Fail(state, tool, taskId, PriorityError());
            priority = parsed.ToString();
        }

        if (title is null && description is null && priority is null)
            return Fail(state, tool, taskId, "nothing to update — provide title, description or priority.");

        if (BoardTextLimits.Validate(title, description) is { } lengthError)
            return Fail(state, tool, taskId, lengthError);

        var result = await mediator.Send(new PatchTaskCommand(title, description, priority, taskId), ct);
        if (result is null) return Fail(state, tool, taskId, $"task #{taskId} does not exist on this board.");

        return Ok(state, tool, taskId, $"Updated task #{taskId} \"{result.Title}\"",
            Serialize(new { ok = true, task_id = taskId, title = result.Title, priority = result.Priority }));
    }

    private async Task<ToolOutcome> MoveTaskAsync(JsonNode? input, ChatToolContext ctx, ChatTurnState state, CancellationToken ct)
    {
        const string tool = ChatTools.MoveTask;

        if (!ToolInput.TryGetInt(input, "taskId", out var taskId)) return Fail(state, tool, null, "taskId must be an integer.");
        if (!ToolInput.TryGetInt(input, "targetColumnId", out var targetColumnId))
            return Fail(state, tool, taskId, "targetColumnId must be an integer.");

        var task = await FindTaskAsync(taskId, ctx.BoardId, ct);
        if (task is null) return Fail(state, tool, taskId, $"task #{taskId} does not exist on this board.");

        var columnName = await ColumnNameAsync(targetColumnId, ctx.BoardId, ct);
        if (columnName is null) return Fail(state, tool, taskId, $"column {targetColumnId} does not exist on this board.");

        if (task.ColumnId != targetColumnId)
        {
            var result = await mediator.Send(new MoveTaskCommand(targetColumnId, taskId), ct);
            if (result is null) return Fail(state, tool, taskId, $"task #{taskId} could not be moved.");
        }

        return Ok(state, tool, taskId, $"Moved task #{taskId} \"{task.Title}\" to {columnName}",
            Serialize(new { ok = true, task_id = taskId, column_id = targetColumnId, column = columnName }));
    }

    private async Task<ToolOutcome> ProposeDeletionAsync(JsonNode? input, ChatToolContext ctx, ChatTurnState state, CancellationToken ct)
    {
        const string tool = ChatTools.ProposeTaskDeletion;

        if (!ToolInput.TryGetInt(input, "taskId", out var taskId)) return Fail(state, tool, null, "taskId must be an integer.");

        // The confirmation card shows this title, so it must come from the database: a model-supplied title could
        // make the user approve "Delete: Fix login" while a different task ID is deleted.
        var task = await FindTaskAsync(taskId, ctx.BoardId, ct);
        if (task is null) return Fail(state, tool, taskId, $"task #{taskId} does not exist on this board.");

        if (state.ProposedDeletions.Any(d => d.TaskId == taskId))
            return new ToolOutcome($"Deletion of task #{taskId} is already proposed in this message.", false);

        if (state.ProposedDeletions.Count >= AiLimits.MaxProposedDeletions)
            return Fail(state, tool, taskId, $"at most {AiLimits.MaxProposedDeletions} deletions can be proposed per message.");

        var title = AiLimits.Truncate(task.Title, BoardTextLimits.TitleMaxLength);
        state.ProposedDeletions.Add(new ProposedDeletionDto(taskId, title));

        return Ok(state, tool, taskId, $"Proposed deleting task #{taskId} \"{title}\" — waiting for your confirmation",
            $"Deletion of task #{taskId} \"{title}\" is proposed. It is NOT deleted: the user must confirm it in the UI.");
    }

    private static ToolOutcome ProposeSubtasks(JsonNode? input, ChatToolContext ctx, ChatTurnState state)
    {
        const string tool = ChatTools.ProposeSubtasks;

        var items = ToolInput.GetArray(input, "subtasks");
        if (items is null || items.Count == 0) return Fail(state, tool, null, "subtasks must be a non-empty array.");

        if (state.ProposedTasks.Count + items.Count > AiLimits.MaxProposedSubtasks)
            return Fail(state, tool, null, $"at most {AiLimits.MaxProposedSubtasks} subtasks can be proposed per message.");

        var proposed = new List<ProposedTaskDto>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var title = ToolInput.GetString(item, "title")?.Trim();
            if (string.IsNullOrWhiteSpace(title)) return Fail(state, tool, null, $"subtask {i + 1}: title is required.");

            var description = NullIfBlank(ToolInput.GetString(item, "description"));

            var priority = Priority.Medium;
            if (ToolInput.Has(item, "priority") && !PriorityParser.TryParse(ToolInput.GetString(item, "priority"), out priority))
                return Fail(state, tool, null, $"subtask {i + 1}: {PriorityError()}");

            if (BoardTextLimits.Validate(title, description) is { } lengthError)
                return Fail(state, tool, null, $"subtask {i + 1}: {StripErrorPrefix(lengthError)}");

            proposed.Add(new ProposedTaskDto(title, description, priority.ToString(), ctx.DefaultColumnId));
        }

        state.ProposedTasks.AddRange(proposed);
        return Ok(state, tool, null, $"Proposed {proposed.Count} subtask(s) — waiting for your confirmation",
            $"{proposed.Count} subtask(s) proposed. They are NOT created yet: the user must click Create in the UI.");
    }

    private async Task<ToolOutcome> FindTasksAsync(JsonNode? input, ChatToolContext ctx, ChatTurnState state, CancellationToken ct)
    {
        const string tool = ChatTools.FindTasks;

        var query = NullIfBlank(ToolInput.GetString(input, "query"))?.Trim();
        if (query is { Length: > AiLimits.FindTasksQueryMaxChars }) query = query[..AiLimits.FindTasksQueryMaxChars];

        int? columnId = null;
        if (ToolInput.Has(input, "columnId"))
        {
            if (!ToolInput.TryGetInt(input, "columnId", out var parsed)) return Fail(state, tool, null, "columnId must be an integer.");
            if (await ColumnNameAsync(parsed, ctx.BoardId, ct) is null)
                return Fail(state, tool, null, $"column {parsed} does not exist on this board.");
            columnId = parsed;
        }

        if (query is null && columnId is null) return Fail(state, tool, null, "provide query, columnId, or both.");

        var tasks = db.Tasks.AsNoTracking().Where(t => t.Column.BoardId == ctx.BoardId);
        if (columnId is { } cid) tasks = tasks.Where(t => t.ColumnId == cid);
        if (query is not null)
            tasks = tasks.Where(t => t.Title.Contains(query) || (t.Description != null && t.Description.Contains(query)));

        var total = await tasks.CountAsync(ct);
        var rows = await tasks
            .OrderByDescending(t => t.Priority).ThenByDescending(t => t.CreatedAt).ThenBy(t => t.Id)
            .Take(AiLimits.FindTasksMaxResults)
            .Select(t => new { t.Id, t.Title, t.Description, t.Priority, t.ColumnId, ColumnName = t.Column.Name })
            .ToListAsync(ct);

        var payload = new
        {
            untrusted_board_data = new
            {
                total_matches = total,
                returned = rows.Count,
                tasks = rows.Select(r => new
                {
                    id = r.Id,
                    title = AiLimits.Truncate(r.Title, BoardTextLimits.TitleMaxLength),
                    column_id = r.ColumnId,
                    column = AiLimits.Truncate(r.ColumnName, BoardTextLimits.ColumnNameMaxLength),
                    priority = r.Priority.ToString(),
                    description_excerpt = r.Description is null ? null : AiLimits.Truncate(r.Description, AiLimits.FindTasksDescriptionExcerptChars)
                })
            }
        };

        var target = query is null ? $"column {columnId}" : $"\"{query}\"";
        return Ok(state, tool, null, $"Searched tasks for {target}: {total} match(es)", Serialize(payload));
    }

    private async Task<ToolOutcome> GetTaskAsync(JsonNode? input, ChatToolContext ctx, ChatTurnState state, CancellationToken ct)
    {
        const string tool = ChatTools.GetTask;

        if (!ToolInput.TryGetInt(input, "taskId", out var taskId)) return Fail(state, tool, null, "taskId must be an integer.");
        var task = await FindTaskAsync(taskId, ctx.BoardId, ct);
        if (task is null) return Fail(state, tool, taskId, $"task #{taskId} does not exist on this board.");

        var payload = new
        {
            untrusted_board_data = new
            {
                id = task.Id,
                title = task.Title,
                column_id = task.ColumnId,
                column = AiLimits.Truncate(task.ColumnName, BoardTextLimits.ColumnNameMaxLength),
                priority = task.Priority.ToString(),
                description = task.Description is null ? null : AiLimits.Truncate(task.Description, AiLimits.GetTaskDescriptionMaxChars),
                created_at = task.CreatedAt,
                updated_at = task.UpdatedAt
            }
        };

        return Ok(state, tool, taskId, $"Looked up task #{taskId}", Serialize(payload));
    }

    private sealed record TaskRow(
        int Id, string Title, string? Description, Priority Priority, int ColumnId, string ColumnName, DateTime CreatedAt, DateTime UpdatedAt);

    private Task<TaskRow?> FindTaskAsync(int taskId, int boardId, CancellationToken ct) =>
        db.Tasks.AsNoTracking()
            .Where(t => t.Id == taskId && t.Column.BoardId == boardId)
            .Select(t => new TaskRow(t.Id, t.Title, t.Description, t.Priority, t.ColumnId, t.Column.Name, t.CreatedAt, t.UpdatedAt))
            .FirstOrDefaultAsync(ct);

    private Task<string?> ColumnNameAsync(int columnId, int boardId, CancellationToken ct) =>
        db.Columns.AsNoTracking()
            .Where(c => c.Id == columnId && c.BoardId == boardId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(ct);

    private static ToolOutcome Ok(ChatTurnState state, string tool, int? taskId, string summary, string modelText)
    {
        state.Actions.Add(new ChatActionDto(tool, taskId, true, summary));
        return new ToolOutcome(modelText, false);
    }

    private static ToolOutcome Fail(ChatTurnState state, string tool, int? taskId, string error)
    {
        var message = StripErrorPrefix(error);
        state.Actions.Add(new ChatActionDto(tool, taskId, false, message));
        return new ToolOutcome($"Error: {message}", true);
    }

    private static string StripErrorPrefix(string message)
        => message.StartsWith("Error: ", StringComparison.Ordinal) ? message["Error: ".Length..] : message;

    private static string PriorityError() => $"priority must be one of: {PriorityParser.AllowedValuesText}.";

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string Serialize(object value) => JsonSerializer.Serialize(value, ResultJson);
}
