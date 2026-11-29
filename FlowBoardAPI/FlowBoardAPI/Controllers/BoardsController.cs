using FlowBoardAPI.Features.Boards;
using FlowBoardAPI.Features.Boards.Chat;
using FlowBoardAPI.Features.Boards.GetBoard;
using FlowBoardAPI.Features.Boards.ReorderColumns;
using FlowBoardAPI.Features.Boards.SummarizeBoard;
using FlowBoardAPI.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FlowBoardAPI.Controllers;

[ApiController]
[Route("api/boards")]
public class BoardsController(IMediator mediator, ChatStreamHandler chatStreamHandler, IAiBudget budget) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetBoard(int id)
    {
        var board = await mediator.Send(new GetBoardQuery(id));
        return board is null ? NotFound() : Ok(board);
    }

    [HttpPut("{boardId:int}/columns/reorder")]
    [EnableRateLimiting(RateLimitPolicies.Writes)]
    public async Task<IActionResult> ReorderColumns(int boardId, ReorderColumnsCommand command)
    {
        await mediator.Send(command with { BoardId = boardId });
        return NoContent();
    }

    [HttpGet("{id:int}/summary")]
    [EnableRateLimiting(RateLimitPolicies.Ai)]
    public async Task<IActionResult> SummarizeBoard(int id, CancellationToken ct)
    {
        if (await budget.IsExhaustedAsync(ct))
            return StatusCode(StatusCodes.Status429TooManyRequests, new { message = AiBudget.ExhaustedMessage });

        // The token is passed on so a disconnected client also cancels the paid Claude call.
        var result = await mediator.Send(new SummarizeBoardQuery(id), ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:int}/chat/stream")]
    [EnableRateLimiting(RateLimitPolicies.Ai)]
    [RequestSizeLimit(AiLimits.ChatRequestMaxBytes)]
    public async Task ChatStream(int id, [FromBody] ChatRequest request, CancellationToken ct)
    {
        if (await budget.IsExhaustedAsync(ct))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await Response.WriteAsJsonAsync(new { message = AiBudget.ExhaustedMessage }, ct);
            return;
        }

        await chatStreamHandler.StreamAsync(id, request, Response, ct);
    }
}
