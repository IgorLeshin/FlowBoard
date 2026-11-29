using FlowBoardAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Board> Boards => Set<Board>();
    public DbSet<Column> Columns => Set<Column>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<AiUsageDay> AiUsageDays => Set<AiUsageDay>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskItem>().ToTable("Tasks");
        modelBuilder.Entity<AiUsageDay>().HasKey(d => d.Date);
    }
}
