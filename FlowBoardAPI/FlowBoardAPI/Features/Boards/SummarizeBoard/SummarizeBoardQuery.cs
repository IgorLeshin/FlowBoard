using MediatR;

namespace FlowBoardAPI.Features.Boards.SummarizeBoard;

public record SummarizeBoardQuery(int BoardId) : IRequest<BoardSummaryDto?>;
