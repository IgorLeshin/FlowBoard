using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Columns.CreateColumn;

public class CreateColumnCommandHandler(IColumnService columnService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<CreateColumnCommand, ColumnDto>
{
    public async Task<ColumnDto> Handle(CreateColumnCommand request, CancellationToken cancellationToken)
    {
        var column = await columnService.CreateColumnAsync(
            new CreateColumnRequest(request.Name, request.BoardId, request.Position));
        await hubContext.Clients.Group($"board-{request.BoardId}").SendAsync("BoardUpdated", cancellationToken);
        return column;
    }
}
