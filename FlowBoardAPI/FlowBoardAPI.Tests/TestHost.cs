using FlowBoardAPI.Data;
using FlowBoardAPI.Features.Boards.Chat;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Models;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBoardAPI.Tests;

/// <summary>
/// Real MediatR handlers over an in-memory SQLite database. Seeds board 1 (the app's board) and board 2,
/// which exists only to check that tools cannot touch another board's tasks or columns.
/// </summary>
public sealed class TestHost : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _services;

    public const int BoardId = 1;
    public const int ToDoColumnId = 1;
    public const int InProgressColumnId = 2;
    public const int DoneColumnId = 3;
    public const int OtherBoardColumnId = 4;
    public const int OtherBoardTaskId = 100;

    public TestHost()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(o => o.UseSqlite(_connection));
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(AppDbContext).Assembly));
        services.AddSingleton<IHubContext<BoardHub>, NoopHubContext>();
        services.AddScoped<ChatToolExecutor>();
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated();
        Seed(db);
    }

    public IServiceScope CreateScope() => _services.CreateScope();

    public AppDbContext NewDb() => CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    public int AddTask(string title, int columnId = ToDoColumnId, string? description = null, Priority priority = Priority.Medium)
    {
        using var scope = CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var task = new TaskItem
        {
            Title = title,
            Description = description,
            Priority = priority,
            ColumnId = columnId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Tasks.Add(task);
        db.SaveChanges();
        return task.Id;
    }

    private static void Seed(AppDbContext db)
    {
        db.Boards.AddRange(new Board { Id = BoardId, Name = "FlowBoard" }, new Board { Id = 2, Name = "Other" });
        db.Columns.AddRange(
            new Column { Id = ToDoColumnId, Name = "To Do", Order = 0, BoardId = BoardId },
            new Column { Id = InProgressColumnId, Name = "In Progress", Order = 1, BoardId = BoardId },
            new Column { Id = DoneColumnId, Name = "Done", Order = 2, BoardId = BoardId },
            new Column { Id = OtherBoardColumnId, Name = "Elsewhere", Order = 0, BoardId = 2 });
        db.Tasks.Add(new TaskItem
        {
            Id = OtherBoardTaskId,
            Title = "Task on another board",
            ColumnId = OtherBoardColumnId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        db.SaveChanges();
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    private sealed class NoopHubContext : IHubContext<BoardHub>
    {
        public IHubClients Clients { get; } = new NoopClients();
        public IGroupManager Groups { get; } = new NoopGroups();
    }

    private sealed class NoopClients : IHubClients
    {
        private static readonly IClientProxy Proxy = new NoopProxy();
        public IClientProxy All => Proxy;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Client(string connectionId) => Proxy;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
        public IClientProxy Group(string groupName) => Proxy;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
        public IClientProxy User(string userId) => Proxy;
        public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
    }

    private sealed class NoopProxy : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoopGroups : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
