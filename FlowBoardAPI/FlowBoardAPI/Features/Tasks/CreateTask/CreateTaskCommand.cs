using System.ComponentModel.DataAnnotations;
using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Tasks.CreateTask;

public record CreateTaskCommand(
    [Required, StringLength(BoardTextLimits.TitleMaxLength, MinimumLength = 1)] string Title,
    [StringLength(BoardTextLimits.DescriptionMaxLength)] string? Description,
    string Priority,
    int ColumnId) : IRequest<TaskDto?>;
