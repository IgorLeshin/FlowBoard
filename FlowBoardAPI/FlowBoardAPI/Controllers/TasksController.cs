using FlowBoardAPI.Features.Tasks.CreateTask;
using FlowBoardAPI.Features.Tasks.DeleteTask;
using FlowBoardAPI.Features.Tasks.MoveTask;
using FlowBoardAPI.Features.Tasks.UpdateTask;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace FlowBoardAPI.Controllers;

[ApiController]
[Route("api/tasks")]
public class TasksController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateTask(CreateTaskCommand command)
    {
        var task = await mediator.Send(command);
        return task is null ? BadRequest(new { message = "Column not found." }) : Ok(task);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateTask(int id, UpdateTaskCommand command)
    {
        var task = await mediator.Send(command with { Id = id });
        return task is null ? NotFound() : Ok(task);
    }

    [HttpPut("{id:int}/move")]
    public async Task<IActionResult> MoveTask(int id, MoveTaskCommand command)
    {
        var task = await mediator.Send(command with { Id = id });
        return task is null ? NotFound() : Ok(task);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteTask(int id)
    {
        var deleted = await mediator.Send(new DeleteTaskCommand(id));
        return deleted ? NoContent() : NotFound();
    }
}
