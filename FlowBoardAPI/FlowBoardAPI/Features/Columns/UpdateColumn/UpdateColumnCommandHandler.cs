using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Columns.UpdateColumn;

public class UpdateColumnCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<UpdateColumnCommand, ColumnDto?>
{
    public async Task<ColumnDto?> Handle(UpdateColumnCommand request, CancellationToken cancellationToken)
    {
        var column = await db.Columns.FindAsync(request.Id);
        if (column is null) return null;

        column.Name = request.Name;
        await db.SaveChangesAsync(cancellationToken);

        await hubContext.Clients.Group($"board-{column.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return new ColumnDto(column.Id, column.Name, column.Order, column.BoardId, []);
    }
}
