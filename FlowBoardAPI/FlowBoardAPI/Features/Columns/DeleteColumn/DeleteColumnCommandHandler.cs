using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Columns.DeleteColumn;

public class DeleteColumnCommandHandler(IColumnService columnService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<DeleteColumnCommand, bool>
{
    public async Task<bool> Handle(DeleteColumnCommand request, CancellationToken cancellationToken)
    {
        var deleted = await columnService.DeleteColumnAsync(request.Id);
        if (deleted)
            await hubContext.Clients.Group("board-1").SendAsync("BoardUpdated", cancellationToken);
        return deleted;
    }
}
