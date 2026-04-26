using FlowBoardAPI.Data;
using FlowBoardAPI.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.DeleteTask;

public class DeleteTaskCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<DeleteTaskCommand, bool>
{
    public async Task<bool> Handle(DeleteTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await db.Tasks.FindAsync(request.Id);
        if (task is null) return false;

        var column = await db.Columns.FindAsync(task.ColumnId);
        db.Tasks.Remove(task);
        await db.SaveChangesAsync(cancellationToken);

        await hubContext.Clients.Group($"board-{column!.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return true;
    }
}
