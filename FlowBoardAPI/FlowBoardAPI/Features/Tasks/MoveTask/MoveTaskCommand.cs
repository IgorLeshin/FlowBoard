using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Tasks.MoveTask;

public record MoveTaskCommand(int ColumnId, int Id = 0) : IRequest<TaskDto?>;
