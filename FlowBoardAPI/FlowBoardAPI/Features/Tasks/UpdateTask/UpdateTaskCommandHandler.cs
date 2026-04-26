using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Models;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.UpdateTask;

public class UpdateTaskCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<UpdateTaskCommand, TaskDto?>
{
    public async Task<TaskDto?> Handle(UpdateTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await db.Tasks.FindAsync(request.Id);
        if (task is null) return null;

        if (!Enum.TryParse<Priority>(request.Priority, ignoreCase: true, out var priority))
            priority = Priority.Medium;

        task.Title = request.Title;
        task.Description = request.Description;
        task.Priority = priority;
        task.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        var column = await db.Columns.FindAsync(task.ColumnId);
        await hubContext.Clients.Group($"board-{column!.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return new TaskDto(task.Id, task.Title, task.Description, task.Priority.ToString(),
            task.ColumnId, task.CreatedAt, task.UpdatedAt);
    }
}
