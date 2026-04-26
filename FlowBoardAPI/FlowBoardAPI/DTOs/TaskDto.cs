namespace FlowBoardAPI.DTOs;

public record TaskDto(
    int Id,
    string Title,
    string? Description,
    string Priority,
    int ColumnId,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record CreateTaskRequest(
    string Title,
    string? Description,
    string Priority,
    int ColumnId);

public record UpdateTaskRequest(
    string Title,
    string? Description,
    string Priority);

public record MoveTaskRequest(int ColumnId);
