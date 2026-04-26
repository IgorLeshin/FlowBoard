using FlowBoardAPI.DTOs;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Services;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace FlowBoardAPI.Features.Tasks.CreateTask;

public class CreateTaskCommandHandler(ITaskService taskService, IHubContext<BoardHub> hubContext)
    : IRequestHandler<CreateTaskCommand, TaskDto?>
{
    public async Task<TaskDto?> Handle(CreateTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await taskService.CreateTaskAsync(
            new CreateTaskRequest(request.Title, request.Description, request.Priority, request.ColumnId));
        if (task is not null)
            await hubContext.Clients.Group("board-1").SendAsync("BoardUpdated", cancellationToken);
        return task;
    }
}
