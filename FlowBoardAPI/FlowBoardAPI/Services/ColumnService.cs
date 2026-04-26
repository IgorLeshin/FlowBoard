using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Services;

public class ColumnService(AppDbContext db) : IColumnService
{
    public async System.Threading.Tasks.Task<ColumnDto> CreateColumnAsync(CreateColumnRequest request)
    {
        var columns = await db.Columns
            .Where(c => c.BoardId == request.BoardId)
            .OrderBy(c => c.Order)
            .ToListAsync();

        int insertAt;
        if (request.Position is null || request.Position > columns.Count + 1)
        {
            insertAt = columns.Count + 1;
        }
        else
        {
            insertAt = Math.Max(1, request.Position.Value);
            foreach (var col in columns.Where(c => c.Order >= insertAt))
                col.Order++;
        }

        var column = new Column
        {
            Name = request.Name,
            BoardId = request.BoardId,
            Order = insertAt
        };
        db.Columns.Add(column);
        await db.SaveChangesAsync();

        return new ColumnDto(column.Id, column.Name, column.Order, column.BoardId, []);
    }

    public async System.Threading.Tasks.Task<ColumnDto?> UpdateColumnAsync(int id, UpdateColumnRequest request)
    {
        var column = await db.Columns.FindAsync(id);
        if (column is null) return null;

        column.Name = request.Name;
        await db.SaveChangesAsync();

        return new ColumnDto(column.Id, column.Name, column.Order, column.BoardId, []);
    }

    public async System.Threading.Tasks.Task<bool> DeleteColumnAsync(int id)
    {
        var column = await db.Columns.FindAsync(id);
        if (column is null) return false;

        var hasTasks = await db.Tasks.AnyAsync(t => t.ColumnId == id);
        if (hasTasks)
            throw new InvalidOperationException("Column is not empty. Move or delete all tasks first.");

        db.Columns.Remove(column);

        var remaining = await db.Columns
            .Where(c => c.BoardId == column.BoardId && c.Order > column.Order)
            .ToListAsync();
        foreach (var col in remaining)
            col.Order--;

        await db.SaveChangesAsync();
        return true;
    }

    public async System.Threading.Tasks.Task ReorderColumnsAsync(int boardId, int[] orderedColumnIds)
    {
        var columns = await db.Columns
            .Where(c => c.BoardId == boardId)
            .ToListAsync();

        for (int i = 0; i < orderedColumnIds.Length; i++)
        {
            var col = columns.FirstOrDefault(c => c.Id == orderedColumnIds[i]);
            if (col is not null)
                col.Order = i + 1;
        }

        await db.SaveChangesAsync();
    }
}
