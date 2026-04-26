using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Models;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.CreateTask;

public class CreateTaskCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<CreateTaskCommand, TaskDto?>
{
    public async Task<TaskDto?> Handle(CreateTaskCommand request, CancellationToken cancellationToken)
    {
        var column = await db.Columns.FindAsync(request.ColumnId);
        if (column is null) return null;

        if (!Enum.TryParse<Priority>(request.Priority, ignoreCase: true, out var priority))
            priority = Priority.Medium;

        var now = DateTime.UtcNow;
        var task = new TaskItem
        {
            Title = request.Title,
            Description = request.Description,
            Priority = priority,
            ColumnId = request.ColumnId,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Tasks.Add(task);
        await db.SaveChangesAsync(cancellationToken);

        await hubContext.Clients.Group($"board-{column.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return new TaskDto(task.Id, task.Title, task.Description, task.Priority.ToString(),
            task.ColumnId, task.CreatedAt, task.UpdatedAt);
    }
}
