using FlowBoardAPI.Data;
using FlowBoardAPI.DTOs;
using FlowBoardAPI.Models;

namespace FlowBoardAPI.Services;

public class TaskService(AppDbContext db) : ITaskService
{
    public async System.Threading.Tasks.Task<TaskDto?> CreateTaskAsync(CreateTaskRequest request)
    {
        var columnExists = await db.Columns.FindAsync(request.ColumnId);
        if (columnExists is null) return null;

        if (!Enum.TryParse<Priority>(request.Priority, ignoreCase: true, out var priority))
            priority = Priority.Medium;

        var now = DateTime.UtcNow;
        var task = new TaskItem
        {
            Title = request.Title,
            Description = request.Description,
            Priority = priority,
            ColumnId = request.ColumnId,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        return ToDto(task);
    }

    public async System.Threading.Tasks.Task<TaskDto?> UpdateTaskAsync(int id, UpdateTaskRequest request)
    {
        var task = await db.Tasks.FindAsync(id);
        if (task is null) return null;

        if (!Enum.TryParse<Priority>(request.Priority, ignoreCase: true, out var priority))
            priority = Priority.Medium;

        task.Title = request.Title;
        task.Description = request.Description;
        task.Priority = priority;
        task.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return ToDto(task);
    }

    public async System.Threading.Tasks.Task<TaskDto?> MoveTaskAsync(int id, MoveTaskRequest request)
    {
        var task = await db.Tasks.FindAsync(id);
        if (task is null) return null;

        var columnExists = await db.Columns.FindAsync(request.ColumnId);
        if (columnExists is null) return null;

        task.ColumnId = request.ColumnId;
        task.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return ToDto(task);
    }

    public async System.Threading.Tasks.Task<bool> DeleteTaskAsync(int id)
    {
        var task = await db.Tasks.FindAsync(id);
        if (task is null) return false;

        db.Tasks.Remove(task);
        await db.SaveChangesAsync();
        return true;
    }

    private static TaskDto ToDto(TaskItem t) =>
        new(t.Id, t.Title, t.Description, t.Priority.ToString(),
            t.ColumnId, t.CreatedAt, t.UpdatedAt);
}
