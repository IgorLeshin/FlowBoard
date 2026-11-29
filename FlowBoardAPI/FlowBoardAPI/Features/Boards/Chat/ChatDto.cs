namespace FlowBoardAPI.Features.Boards.Chat;

public record ProposedTaskDto(string Title, string? Description, string Priority, int ColumnId);

/// <summary>A deletion waiting for the user's confirmation. TaskTitle always comes from the database, never from the model.</summary>
public record ProposedDeletionDto(int TaskId, string TaskTitle);

/// <summary>
/// One tool call the server ran (or skipped). Shown to the user as a checklist, so what actually happened on the board
/// does not depend on the model describing its own actions correctly.
/// </summary>
public record ChatActionDto(string Tool, int? TaskId, bool Ok, string Summary);

/// <summary>Payload of the final SSE "done" event.</summary>
/// <param name="Message">All assistant text streamed during the turn, across every step of the tool loop.</param>
/// <param name="Notice">Server-side notice the user must see (action limit reached, budget exhausted, reply cut off); null when none.</param>
public record ChatDoneDto(
    string Message,
    IReadOnlyList<ProposedTaskDto>? ProposedTasks,
    IReadOnlyList<ProposedDeletionDto>? ProposedDeletions,
    IReadOnlyList<ChatActionDto> Actions,
    string? Notice);
