using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.MoveTask;

public class MoveTaskCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<MoveTaskCommand, TaskDto?>
{
    public async Task<TaskDto?> Handle(MoveTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await db.Tasks.FindAsync(request.Id);
        if (task is null) return null;

        var targetColumn = await db.Columns.FindAsync(request.ColumnId);
        if (targetColumn is null) return null;

        task.ColumnId = request.ColumnId;
        task.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        await hubContext.Clients.Group($"board-{targetColumn.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return new TaskDto(task.Id, task.Title, task.Description, task.Priority.ToString(),
            task.ColumnId, task.CreatedAt, task.UpdatedAt);
    }
}
