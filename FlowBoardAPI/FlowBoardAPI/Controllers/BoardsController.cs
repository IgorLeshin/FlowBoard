using System.ComponentModel.DataAnnotations;
using FlowBoardAPI.Features.Boards.Chat;
using FlowBoardAPI.Features.Boards.GetBoard;
using FlowBoardAPI.Features.Boards.ReorderColumns;
using FlowBoardAPI.Features.Boards.SummarizeBoard;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FlowBoardAPI.Controllers;

[ApiController]
[Route("api/boards")]
public class BoardsController(IMediator mediator, ChatStreamHandler chatStreamHandler) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetBoard(int id)
    {
        var board = await mediator.Send(new GetBoardQuery(id));
        return board is null ? NotFound() : Ok(board);
    }

    [HttpPut("{boardId:int}/columns/reorder")]
    public async Task<IActionResult> ReorderColumns(int boardId, ReorderColumnsCommand command)
    {
        await mediator.Send(command with { BoardId = boardId });
        return NoContent();
    }

    [HttpGet("{id:int}/summary")]
    [EnableRateLimiting(RateLimitPolicies.Ai)]
    public async Task<IActionResult> SummarizeBoard(int id)
    {
        var result = await mediator.Send(new SummarizeBoardQuery(id));
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:int}/chat")]
    [EnableRateLimiting(RateLimitPolicies.Ai)]
    public async Task<IActionResult> Chat(int id, [FromBody] ChatRequest request)
    {
        var result = await mediator.Send(new ChatCommand(id, request.Message));
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:int}/chat/stream")]
    [EnableRateLimiting(RateLimitPolicies.Ai)]
    public async Task ChatStream(int id, [FromBody] ChatRequest request, CancellationToken ct)
        => await chatStreamHandler.StreamAsync(id, request.Message, Response, ct);
}

// [ApiController] rejects requests that fail these checks with 400 before any Anthropic call is made.
public record ChatRequest(
    [Required, StringLength(ChatRequest.MaxMessageLength, MinimumLength = 1)] string Message)
{
    public const int MaxMessageLength = 2000;
}
