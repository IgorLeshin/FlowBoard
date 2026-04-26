using FlowBoardAPI.Data;
using FlowBoardAPI.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Boards.ReorderColumns;

public class ReorderColumnsCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<ReorderColumnsCommand, Unit>
{
    public async Task<Unit> Handle(ReorderColumnsCommand request, CancellationToken cancellationToken)
    {
        var columns = await db.Columns
            .Where(c => c.BoardId == request.BoardId)
            .ToListAsync(cancellationToken);

        for (int i = 0; i < request.OrderedColumnIds.Length; i++)
        {
            var col = columns.FirstOrDefault(c => c.Id == request.OrderedColumnIds[i]);
            if (col is not null)
                col.Order = i + 1;
        }

        await db.SaveChangesAsync(cancellationToken);
        await hubContext.Clients.Group($"board-{request.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return Unit.Value;
    }
}
