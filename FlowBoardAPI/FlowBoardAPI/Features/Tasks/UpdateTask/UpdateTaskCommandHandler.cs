using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.UpdateTask;

public class UpdateTaskCommandHandler(ITaskService taskService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<UpdateTaskCommand, TaskDto?>
{
    public async Task<TaskDto?> Handle(UpdateTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await taskService.UpdateTaskAsync(
            request.Id, new UpdateTaskRequest(request.Title, request.Description, request.Priority));
        if (task is not null)
            await hubContext.Clients.Group("board-1").SendAsync("BoardUpdated", cancellationToken);
        return task;
    }
}
