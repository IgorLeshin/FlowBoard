using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.PatchTask;

public class PatchTaskCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<PatchTaskCommand, TaskDto?>
{
    public async Task<TaskDto?> Handle(PatchTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await db.Tasks.FindAsync([request.Id], cancellationToken);
        if (task is null) return null;

        // The merge happens inside one load-and-save, so callers never need a separate read
        // (a read-then-PUT from the client would lose edits made in between).
        if (request.Title is not null)
            task.Title = request.Title.Trim();
        if (request.Description is not null)
            task.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description;
        if (request.Priority is not null && PriorityParser.TryParse(request.Priority, out var priority))
            task.Priority = priority;
        task.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        var column = await db.Columns.FindAsync([task.ColumnId], cancellationToken);
        if (column is not null)
            await hubContext.Clients.Group($"board-{column.BoardId}").SendAsync("BoardUpdated", cancellationToken);

        return new TaskDto(task.Id, task.Title, task.Description, task.Priority.ToString(),
            task.ColumnId, task.CreatedAt, task.UpdatedAt);
    }
}
