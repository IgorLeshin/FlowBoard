using Anthropic.SDK;
using Anthropic.SDK.Constants;
using Anthropic.SDK.Messaging;
using FlowBoardAPI.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Boards.SummarizeBoard;

public class SummarizeBoardQueryHandler(AppDbContext db, AnthropicClient anthropic)
    : IRequestHandler<SummarizeBoardQuery, BoardSummaryDto?>
{
    public async Task<BoardSummaryDto?> Handle(SummarizeBoardQuery request, CancellationToken cancellationToken)
    {
        var board = await db.Boards
            .Include(b => b.Columns.OrderBy(c => c.Order))
                .ThenInclude(c => c.Tasks)
            .FirstOrDefaultAsync(b => b.Id == request.BoardId, cancellationToken);

        if (board is null) return null;

        var boardText = BuildBoardText(board);

        var parameters = new MessageParameters
        {
            Model = AnthropicModels.Claude45Haiku,
            MaxTokens = 1024,
            System =
            [
                new SystemMessage("Ты ассистент по управлению проектами. Отвечай только на русском языке. Будь краток и конкретен.")
            ],
            Messages =
            [
                new Message(RoleType.User, boardText)
            ]
        };

        var response = await anthropic.Messages.GetClaudeMessageAsync(parameters, cancellationToken);
        var summary = response.Content.OfType<TextContent>().First().Text;

        return new BoardSummaryDto(summary);
    }

    private static string BuildBoardText(Models.Board board)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Проанализируй Kanban-доску и напиши сводку в стиле daily standup.");
        sb.AppendLine();
        sb.AppendLine($"Доска: {board.Name}");
        sb.AppendLine();

        foreach (var column in board.Columns)
        {
            var tasks = column.Tasks
                .OrderByDescending(t => t.Priority)
                .ThenByDescending(t => t.CreatedAt)
                .ToList();

            sb.AppendLine($"=== {column.Name} ({tasks.Count} задач) ===");

            if (tasks.Count == 0)
            {
                sb.AppendLine("  (пусто)");
            }
            else
            {
                foreach (var task in tasks)
                {
                    sb.AppendLine($"- {task.Title} [{task.Priority}]");
                    if (!string.IsNullOrWhiteSpace(task.Description))
                        sb.AppendLine($"  {task.Description}");
                }
            }

            sb.AppendLine();
        }

        sb.AppendLine("Напиши ответ в виде трёх разделов:");
        sb.AppendLine("**Общий статус** — одно предложение о состоянии проекта.");
        sb.AppendLine("**В работе** — что сейчас делается.");
        sb.AppendLine("**Что дальше** — приоритетные задачи из очереди.");
        sb.AppendLine("Если есть проблемы (много критичных задач, колонки пустые или перегружены) — упомяни. 2-3 предложения на раздел.");

        return sb.ToString();
    }
}
