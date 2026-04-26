namespace FlowBoardAPI.DTOs;

public record ColumnDto(
    int Id,
    string Name,
    int Order,
    int BoardId,
    IReadOnlyList<TaskDto> Tasks);
