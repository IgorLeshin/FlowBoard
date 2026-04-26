using MediatR;

namespace FlowBoardAPI.Features.Tasks.DeleteTask;

public record DeleteTaskCommand(int Id) : IRequest<bool>;
