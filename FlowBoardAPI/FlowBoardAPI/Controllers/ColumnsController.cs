using FlowBoardAPI.Features.Columns.CreateColumn;
using FlowBoardAPI.Features.Columns.DeleteColumn;
using FlowBoardAPI.Features.Columns.UpdateColumn;
using FlowBoardAPI.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FlowBoardAPI.Controllers;

[ApiController]
[Route("api/columns")]
[EnableRateLimiting(RateLimitPolicies.Writes)]
public class ColumnsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateColumn(CreateColumnCommand command)
    {
        var column = await mediator.Send(command);
        return Ok(column);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateColumn(int id, UpdateColumnCommand command)
    {
        var column = await mediator.Send(command with { Id = id });
        return column is null ? NotFound() : Ok(column);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteColumn(int id)
    {
        try
        {
            var deleted = await mediator.Send(new DeleteColumnCommand(id));
            return deleted ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}
