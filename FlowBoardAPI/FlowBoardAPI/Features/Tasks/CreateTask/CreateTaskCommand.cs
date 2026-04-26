using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Tasks.CreateTask;

public record CreateTaskCommand(string Title, string? Description, string Priority, int ColumnId) : IRequest<TaskDto?>;
