using MediatR;

namespace FlowBoardAPI.Features.Boards.Chat;

public record ChatCommand(int BoardId, string Message) : IRequest<ChatDto?>;
