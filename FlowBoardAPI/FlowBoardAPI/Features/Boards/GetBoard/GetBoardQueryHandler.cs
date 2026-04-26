using FlowBoardAPI.DTOs;
using FlowBoardAPI.Services;
using MediatR;

namespace FlowBoardAPI.Features.Boards.GetBoard;

public class GetBoardQueryHandler(IBoardService boardService) : IRequestHandler<GetBoardQuery, BoardDto?>
{
    public Task<BoardDto?> Handle(GetBoardQuery request, CancellationToken cancellationToken)
        => boardService.GetBoardAsync(request.Id);
}
