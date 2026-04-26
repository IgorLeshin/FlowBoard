using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Services;

public class BoardService(AppDbContext db) : IBoardService
{
    public async System.Threading.Tasks.Task<BoardDto?> GetBoardAsync(int id)
    {
        var board = await db.Boards
            .Include(b => b.Columns.OrderBy(c => c.Order))
                .ThenInclude(c => c.Tasks)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (board is null) return null;

        var columns = board.Columns
            .Select(c => new ColumnDto(
                c.Id,
                c.Name,
                c.Order,
                c.BoardId,
                c.Tasks
                    .OrderByDescending(t => t.Priority)
                    .ThenByDescending(t => t.CreatedAt)
                    .ThenBy(t => t.Id)
                    .Select(t => new TaskDto(
                        t.Id, t.Title, t.Description,
                        t.Priority.ToString(),
                        t.ColumnId, t.CreatedAt, t.UpdatedAt))
                    .ToList()))
            .ToList();

        return new BoardDto(board.Id, board.Name, columns);
    }
}
