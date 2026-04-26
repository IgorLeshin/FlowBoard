using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Tasks.UpdateTask;

public record UpdateTaskCommand(string Title, string? Description, string Priority, int Id = 0) : IRequest<TaskDto?>;
