using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Boards.GetBoard;

public class GetBoardQueryHandler(AppDbContext db) : IRequestHandler<GetBoardQuery, BoardDto?>
{
    public async Task<BoardDto?> Handle(GetBoardQuery request, CancellationToken cancellationToken)
    {
        var board = await db.Boards
            .Include(b => b.Columns.OrderBy(c => c.Order))
                .ThenInclude(c => c.Tasks)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);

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
