using FlowBoardAPI.Data;
using FlowBoardAPI.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Columns.DeleteColumn;

public class DeleteColumnCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<DeleteColumnCommand, bool>
{
    public async Task<bool> Handle(DeleteColumnCommand request, CancellationToken cancellationToken)
    {
        var column = await db.Columns.FindAsync(request.Id);
        if (column is null) return false;

        var hasTasks = await db.Tasks.AnyAsync(t => t.ColumnId == request.Id, cancellationToken);
        if (hasTasks)
            throw new InvalidOperationException("Column is not empty. Move or delete all tasks first.");

        var boardId = column.BoardId;
        db.Columns.Remove(column);

        var remaining = await db.Columns
            .Where(c => c.BoardId == boardId && c.Order > column.Order)
            .ToListAsync(cancellationToken);
        foreach (var col in remaining)
            col.Order--;

        await db.SaveChangesAsync(cancellationToken);
        await hubContext.Clients.Group($"board-{boardId}").SendAsync("BoardUpdated", cancellationToken);
        return true;
    }
}
