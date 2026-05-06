using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic.SDK;
using Anthropic.SDK.Common;
using Anthropic.SDK.Constants;
using Anthropic.SDK.Messaging;
using FlowBoardAPI.Data;
using FlowBoardAPI.Features.Boards.SummarizeBoard;
using FlowBoardAPI.Features.Tasks.CreateTask;
using FlowBoardAPI.Features.Tasks.DeleteTask;
using FlowBoardAPI.Features.Tasks.MoveTask;
using FlowBoardAPI.Features.Tasks.UpdateTask;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Boards.Chat;

public class ChatCommandHandler(AppDbContext db, AnthropicClient anthropic, IMediator mediator)
    : IRequestHandler<ChatCommand, ChatDto?>
{
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<ChatDto?> Handle(ChatCommand request, CancellationToken cancellationToken)
    {
        var board = await db.Boards
            .Include(b => b.Columns.OrderBy(c => c.Order))
                .ThenInclude(c => c.Tasks)
            .FirstOrDefaultAsync(b => b.Id == request.BoardId, cancellationToken);

        if (board is null) return null;

        var orderedColumns = board.Columns.OrderBy(c => c.Order).ToList();
        var firstColumnId = orderedColumns.FirstOrDefault()?.Id ?? 0;

        var columnsContext = string.Join(", ", orderedColumns.Select(c => $"{c.Id}: {c.Name}"));
        var tasksContext = orderedColumns
            .SelectMany(c => c.Tasks.Select(t => $"{t.Id}: {t.Title} ({c.Name})"))
            .Take(20);
        var tasksStr = string.Join("; ", tasksContext);

        var systemPrompt = $"""
            Ты ассистент управления проектной доской FlowBoard. Отвечай только на русском.
            Доступные колонки: {columnsContext}.
            Задачи на доске: {(string.IsNullOrEmpty(tasksStr) ? "(пусто)" : tasksStr)}.
            При создании задачи без указания колонки используй первую колонку (id={firstColumnId}).
            Используй инструменты для выполнения действий. После выполнения кратко подтверди результат.
            """;

        var tools = BuildTools();
        List<ProposedTaskDto>? proposedTasks = null;
        ProposedDeletionDto? proposedDeletion = null;

        var messages = new List<Message>
        {
            new(RoleType.User, request.Message, null)
        };

        var parameters = new MessageParameters
        {
            Model = AnthropicModels.Claude45Haiku,
            MaxTokens = 2048,
            System = [new SystemMessage(systemPrompt)],
            Tools = tools,
            Messages = messages
        };

        string finalMessage = "";

        while (true)
        {
            var response = await anthropic.Messages.GetClaudeMessageAsync(parameters, cancellationToken);

            messages.Add(new Message { Role = RoleType.Assistant, Content = response.Content });

            if (response.StopReason != "tool_use")
            {
                finalMessage = response.Content.OfType<TextContent>().FirstOrDefault()?.Text ?? "";
                break;
            }

            var toolResults = new List<ContentBase>();
            foreach (var toolUse in response.Content.OfType<ToolUseContent>())
            {
                string result = toolUse.Name switch
                {
                    "create_task" => await ExecuteCreateTask(toolUse, firstColumnId, cancellationToken),
                    "get_board_summary" => await ExecuteGetBoardSummary(request.BoardId, cancellationToken),
                    "propose_subtasks" => ExecuteProposeSubtasks(toolUse, firstColumnId, out proposedTasks),
                    "update_task" => await ExecuteUpdateTask(toolUse, cancellationToken),
                    "move_task" => await ExecuteMoveTask(toolUse, cancellationToken),
                    "propose_task_deletion" => ExecuteProposeDeletion(toolUse, out proposedDeletion),
                    _ => $"Неизвестный инструмент: {toolUse.Name}"
                };

                toolResults.Add(new ToolResultContent
                {
                    ToolUseId = toolUse.Id,
                    Content = [new TextContent { Text = result }]
                });
            }

            messages.Add(new Message { Role = RoleType.User, Content = toolResults });
        }

        return new ChatDto(finalMessage, proposedTasks, proposedDeletion);
    }

    private async Task<string> ExecuteCreateTask(ToolUseContent toolUse, int defaultColumnId, CancellationToken ct)
    {
        var input = toolUse.Input;
        var title = input?["title"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(title)) return "Ошибка: не указано название задачи";

        var description = input?["description"]?.GetValue<string>();
        var priority = input?["priority"]?.GetValue<string>() ?? "Medium";
        var columnId = input?["columnId"]?.GetValue<int>() ?? defaultColumnId;

        var task = await mediator.Send(new CreateTaskCommand(title, description, priority, columnId), ct);
        return task is null ? "Ошибка: колонка не найдена" : $"Создана задача: \"{task.Title}\"";
    }

    private async Task<string> ExecuteGetBoardSummary(int boardId, CancellationToken ct)
    {
        var result = await mediator.Send(new SummarizeBoardQuery(boardId), ct);
        return result?.Summary ?? "Не удалось получить сводку";
    }

    private async Task<string> ExecuteUpdateTask(ToolUseContent toolUse, CancellationToken ct)
    {
        var input = toolUse.Input;
        if (!int.TryParse(input?["taskId"]?.ToString(), out var taskId))
            return "Ошибка: не указан taskId";

        var task = await db.Tasks.FindAsync(taskId);
        if (task is null) return $"Ошибка: задача с id={taskId} не найдена";

        var title       = input?["title"]?.GetValue<string>() ?? task.Title;
        var description = input?["description"]?.GetValue<string>() ?? task.Description;
        var priority    = input?["priority"]?.GetValue<string>() ?? task.Priority.ToString();

        var result = await mediator.Send(new UpdateTaskCommand(title, description, priority, taskId), ct);
        return result is null
            ? $"Ошибка: не удалось обновить задачу id={taskId}"
            : $"Задача обновлена: \"{result.Title}\"";
    }

    private async Task<string> ExecuteMoveTask(ToolUseContent toolUse, CancellationToken ct)
    {
        var input = toolUse.Input;
        if (!int.TryParse(input?["taskId"]?.ToString(), out var taskId))
            return "Ошибка: не указан taskId";
        if (!int.TryParse(input?["targetColumnId"]?.ToString(), out var targetColumnId))
            return "Ошибка: не указан targetColumnId";

        var result = await mediator.Send(new MoveTaskCommand(targetColumnId, taskId), ct);
        return result is null
            ? $"Ошибка: задача {taskId} или колонка {targetColumnId} не найдена"
            : $"Задача \"{result.Title}\" перемещена в колонку {result.ColumnId}";
    }

    private static string ExecuteProposeDeletion(ToolUseContent toolUse, out ProposedDeletionDto? proposed)
    {
        proposed = null;
        var input = toolUse.Input;
        if (!int.TryParse(input?["taskId"]?.ToString(), out var taskId))
            return "Ошибка: не указан taskId";

        var taskTitle = input?["taskTitle"]?.GetValue<string>() ?? $"задача {taskId}";
        proposed = new ProposedDeletionDto(taskId, taskTitle);
        return $"Предложено удаление задачи \"{taskTitle}\" для подтверждения пользователем";
    }

    private static string ExecuteProposeSubtasks(ToolUseContent toolUse, int defaultColumnId, out List<ProposedTaskDto>? proposed)
    {
        proposed = null;
        var subtasksNode = toolUse.Input?["subtasks"]?.AsArray();
        if (subtasksNode is null || subtasksNode.Count == 0) return "Нет подзадач для предложения";

        proposed = subtasksNode
            .Where(n => n is not null)
            .Select(n => new ProposedTaskDto(
                n!["title"]?.GetValue<string>() ?? "Задача",
                n["description"]?.GetValue<string>(),
                n["priority"]?.GetValue<string>() ?? "Medium",
                defaultColumnId
            ))
            .ToList();

        return $"Предложено {proposed.Count} подзадач для подтверждения пользователем";
    }

    private static List<Anthropic.SDK.Common.Tool> BuildTools()
    {
        return
        [
            new Function("create_task", "Создаёт новую задачу на доске в указанной колонке",
                JsonSerializer.SerializeToNode(new
                {
                    type = "object",
                    properties = new
                    {
                        title = new { type = "string", description = "Название задачи" },
                        description = new { type = "string", description = "Описание задачи (опционально)" },
                        priority = new { type = "string", description = "Приоритет задачи", @enum = new[] { "Low", "Medium", "High", "Critical" } },
                        columnId = new { type = "integer", description = "ID колонки, в которую добавить задачу" }
                    },
                    required = new[] { "title", "columnId" }
                })!),

            new Function("get_board_summary", "Возвращает сводку текущего состояния доски в стиле daily standup",
                JsonSerializer.SerializeToNode(new
                {
                    type = "object",
                    properties = new { }
                })!),

            new Function("update_task", "Обновляет существующую задачу (название, описание или приоритет). Можно указать только изменяемые поля.",
                JsonSerializer.SerializeToNode(new
                {
                    type = "object",
                    properties = new
                    {
                        taskId      = new { type = "integer", description = "ID задачи" },
                        title       = new { type = "string",  description = "Новое название (опционально)" },
                        description = new { type = "string",  description = "Новое описание (опционально)" },
                        priority    = new { type = "string",  description = "Новый приоритет", @enum = new[] { "Low", "Medium", "High", "Critical" } }
                    },
                    required = new[] { "taskId" }
                })!),

            new Function("move_task", "Перемещает задачу в другую колонку",
                JsonSerializer.SerializeToNode(new
                {
                    type = "object",
                    properties = new
                    {
                        taskId         = new { type = "integer", description = "ID задачи для перемещения" },
                        targetColumnId = new { type = "integer", description = "ID целевой колонки" }
                    },
                    required = new[] { "taskId", "targetColumnId" }
                })!),

            new Function("propose_task_deletion", "Предлагает пользователю удалить задачу (задача не удаляется до подтверждения)",
                JsonSerializer.SerializeToNode(new
                {
                    type = "object",
                    properties = new
                    {
                        taskId    = new { type = "integer", description = "ID задачи для удаления" },
                        taskTitle = new { type = "string",  description = "Название задачи (для отображения)" }
                    },
                    required = new[] { "taskId", "taskTitle" }
                })!),

            new Function("propose_subtasks", "Предлагает пользователю список подзадач для подтверждения (задачи не создаются, пока пользователь не нажмёт «Создать»)",
                JsonSerializer.SerializeToNode(new
                {
                    type = "object",
                    properties = new
                    {
                        subtasks = new
                        {
                            type = "array",
                            description = "Список предлагаемых подзадач",
                            items = new
                            {
                                type = "object",
                                properties = new
                                {
                                    title = new { type = "string", description = "Название подзадачи" },
                                    description = new { type = "string", description = "Описание (опционально)" },
                                    priority = new { type = "string", description = "Приоритет", @enum = new[] { "Low", "Medium", "High", "Critical" } }
                                },
                                required = new[] { "title" }
                            }
                        }
                    },
                    required = new[] { "subtasks" }
                })!)
        ];
    }
}
