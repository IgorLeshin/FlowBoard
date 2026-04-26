using FlowBoardAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Data;

public static class DbSeeder
{
    public static async System.Threading.Tasks.Task SeedAsync(AppDbContext db)
    {
        if (await db.Boards.AnyAsync()) return;

        var board = new Board { Name = "FlowBoard" };
        db.Boards.Add(board);
        await db.SaveChangesAsync();

        db.Columns.AddRange(
            new Column { Name = "To Do",       Order = 1, BoardId = board.Id },
            new Column { Name = "In Progress", Order = 2, BoardId = board.Id },
            new Column { Name = "Done",        Order = 3, BoardId = board.Id }
        );
        await db.SaveChangesAsync();
    }
}
