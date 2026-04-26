using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.DeleteTask;

public class DeleteTaskCommandHandler(ITaskService taskService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<DeleteTaskCommand, bool>
{
    public async Task<bool> Handle(DeleteTaskCommand request, CancellationToken cancellationToken)
    {
        var deleted = await taskService.DeleteTaskAsync(request.Id);
        if (deleted)
            await hubContext.Clients.Group("board-1").SendAsync("BoardUpdated", cancellationToken);
        return deleted;
    }
}
