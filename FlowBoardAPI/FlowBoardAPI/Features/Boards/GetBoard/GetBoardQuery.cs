using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Boards.GetBoard;

public record GetBoardQuery(int Id) : IRequest<BoardDto?>;
