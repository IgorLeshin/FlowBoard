using System.ComponentModel.DataAnnotations;
using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Tasks.UpdateTask;

public record UpdateTaskCommand(
    [Required, StringLength(BoardTextLimits.TitleMaxLength, MinimumLength = 1)] string Title,
    [StringLength(BoardTextLimits.DescriptionMaxLength)] string? Description,
    string Priority,
    int Id = 0) : IRequest<TaskDto?>;
