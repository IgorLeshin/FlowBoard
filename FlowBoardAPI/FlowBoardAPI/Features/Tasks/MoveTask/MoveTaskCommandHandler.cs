using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.MoveTask;

public class MoveTaskCommandHandler(ITaskService taskService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<MoveTaskCommand, TaskDto?>
{
    public async Task<TaskDto?> Handle(MoveTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await taskService.MoveTaskAsync(request.Id, new MoveTaskRequest(request.ColumnId));
        if (task is not null)
            await hubContext.Clients.Group("board-1").SendAsync("BoardUpdated", cancellationToken);
        return task;
    }
}
