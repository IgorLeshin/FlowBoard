using FlowBoardAPI.DTOs;

namespace FlowBoardAPI.Services;

public interface IColumnService
{
    System.Threading.Tasks.Task<ColumnDto> CreateColumnAsync(CreateColumnRequest request);
    System.Threading.Tasks.Task<ColumnDto?> UpdateColumnAsync(int id, UpdateColumnRequest request);
    System.Threading.Tasks.Task<bool> DeleteColumnAsync(int id);
    System.Threading.Tasks.Task ReorderColumnsAsync(int boardId, int[] orderedColumnIds);
}
