using System.ComponentModel.DataAnnotations;
using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Tasks.PatchTask;

/// <summary>
/// Partial update: a null field keeps the current value. An empty Description clears it; an empty Title is rejected.
/// Used by the MCP server (so agents cannot reset fields they did not mean to change) and by the chat's update_task tool.
/// </summary>
public record PatchTaskCommand(
    [StringLength(BoardTextLimits.TitleMaxLength, MinimumLength = 1)] string? Title,
    [StringLength(BoardTextLimits.DescriptionMaxLength)] string? Description,
    string? Priority,
    int Id = 0) : IRequest<TaskDto?>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Title is not null && string.IsNullOrWhiteSpace(Title))
            yield return new ValidationResult("Title cannot be blank.", [nameof(Title)]);
        if (Priority is not null && !PriorityParser.TryParse(Priority, out _))
            yield return new ValidationResult($"Priority must be one of: {PriorityParser.AllowedValuesText}.", [nameof(Priority)]);
    }
}
