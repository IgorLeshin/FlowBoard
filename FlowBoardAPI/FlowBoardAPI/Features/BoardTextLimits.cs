namespace FlowBoardAPI.Features;

/// <summary>
/// Length limits for board text (task titles, descriptions, column names). This text is fed into every Claude prompt (chat context, board summary),
/// so unbounded fields would let anyone inflate the token cost of each AI request.
/// Enforced on the HTTP API via DataAnnotations on the commands, and on the AI tool path via <see cref="Validate"/>
/// (the AI tools send commands through MediatR directly, which bypasses MVC model validation).
/// Keep in sync with TASK_TITLE_MAX_LENGTH / TASK_DESCRIPTION_MAX_LENGTH in FlowBoardUI/src/api/client.ts.
/// </summary>
public static class BoardTextLimits
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const int ColumnNameMaxLength = 100;

    /// <returns>An error message for the AI tool result, or null when the values are within limits.</returns>
    public static string? Validate(string? title, string? description)
    {
        if (title is { Length: > TitleMaxLength })
            return $"Error: task title must be at most {TitleMaxLength} characters.";
        if (description is { Length: > DescriptionMaxLength })
            return $"Error: task description must be at most {DescriptionMaxLength} characters.";
        return null;
    }
}
