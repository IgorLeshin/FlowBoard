using MediatR;

namespace FlowBoardAPI.Features.Columns.DeleteColumn;

public record DeleteColumnCommand(int Id) : IRequest<bool>;
