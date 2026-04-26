using MediatR;

namespace FlowBoardAPI.Features.Boards.ReorderColumns;

public record ReorderColumnsCommand(int[] OrderedColumnIds, int BoardId = 0) : IRequest<Unit>;
