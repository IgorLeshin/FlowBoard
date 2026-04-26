using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Models;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Columns.CreateColumn;

public class CreateColumnCommandHandler(AppDbContext db, IHubContext<BoardHub> hubContext)
    : IRequestHandler<CreateColumnCommand, ColumnDto>
{
    public async Task<ColumnDto> Handle(CreateColumnCommand request, CancellationToken cancellationToken)
    {
        var columns = await db.Columns
            .Where(c => c.BoardId == request.BoardId)
            .OrderBy(c => c.Order)
            .ToListAsync(cancellationToken);

        int insertAt;
        if (request.Position is null || request.Position > columns.Count + 1)
        {
            insertAt = columns.Count + 1;
        }
        else
        {
            insertAt = Math.Max(1, request.Position.Value);
            foreach (var col in columns.Where(c => c.Order >= insertAt))
                col.Order++;
        }

        var column = new Column
        {
            Name = request.Name,
            BoardId = request.BoardId,
            Order = insertAt
        };
        db.Columns.Add(column);
        await db.SaveChangesAsync(cancellationToken);

        await hubContext.Clients.Group($"board-{request.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return new ColumnDto(column.Id, column.Name, column.Order, column.BoardId, []);
    }
}
