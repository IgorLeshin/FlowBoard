using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Boards.ReorderColumns;

public class ReorderColumnsCommandHandler(IColumnService columnService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<ReorderColumnsCommand, Unit>
{
    public async Task<Unit> Handle(ReorderColumnsCommand request, CancellationToken cancellationToken)
    {
        await columnService.ReorderColumnsAsync(request.BoardId, request.OrderedColumnIds);
        await hubContext.Clients.Group($"board-{request.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return Unit.Value;
    }
}
