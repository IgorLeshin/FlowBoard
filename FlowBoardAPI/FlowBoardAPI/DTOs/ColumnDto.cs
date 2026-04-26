namespace FlowBoardAPI.DTOs;

public record ColumnDto(
    int Id,
    string Name,
    int Order,
    int BoardId,
    IReadOnlyList<TaskDto> Tasks);

public record CreateColumnRequest(string Name, int BoardId, int? Position);

public record UpdateColumnRequest(string Name);

public record ReorderColumnsRequest(int[] OrderedColumnIds);
