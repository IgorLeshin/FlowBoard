namespace FlowBoardAPI.DTOs;

public record BoardDto(int Id, string Name, IReadOnlyList<ColumnDto> Columns);
