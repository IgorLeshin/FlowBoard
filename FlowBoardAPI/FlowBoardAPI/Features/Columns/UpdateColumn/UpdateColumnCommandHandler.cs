using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Columns.UpdateColumn;

public class UpdateColumnCommandHandler(IColumnService columnService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<UpdateColumnCommand, ColumnDto?>
{
    public async Task<ColumnDto?> Handle(UpdateColumnCommand request, CancellationToken cancellationToken)
    {
        var column = await columnService.UpdateColumnAsync(request.Id, new UpdateColumnRequest(request.Name));
        if (column is not null)
            await hubContext.Clients.Group("board-1").SendAsync("BoardUpdated", cancellationToken);
        return column;
    }
}
