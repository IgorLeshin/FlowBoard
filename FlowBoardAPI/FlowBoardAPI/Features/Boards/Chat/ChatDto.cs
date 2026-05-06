namespace FlowBoardAPI.Features.Boards.Chat;

public record ProposedTaskDto(string Title, string? Description, string Priority, int ColumnId);
public record ProposedDeletionDto(int TaskId, string TaskTitle);
public record ChatDto(string Message, List<ProposedTaskDto>? ProposedTasks, ProposedDeletionDto? ProposedDeletion);
