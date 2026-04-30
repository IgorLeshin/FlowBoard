using FlowBoardAPI.Features.Boards.GetBoard;
using FlowBoardAPI.Features.Boards.ReorderColumns;
using FlowBoardAPI.Features.Boards.SummarizeBoard;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace FlowBoardAPI.Controllers;

[ApiController]
[Route("api/boards")]
public class BoardsController(IMediator mediator) : ControllerBase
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
    public async Task<IActionResult> SummarizeBoard(int id)
    {
        var result = await mediator.Send(new SummarizeBoardQuery(id));
        return result is null ? NotFound() : Ok(result);
    }
}
