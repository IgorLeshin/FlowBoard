namespace FlowBoardAPI.DTOs;

public record TaskDto(
    int Id,
    string Title,
    string? Description,
    string Priority,
    int ColumnId,
    DateTime CreatedAt,
    DateTime UpdatedAt);
