using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Json.Nodes;
using Anthropic.SDK.Messaging;
using FlowBoardAPI.Data;
using FlowBoardAPI.Features.Boards;
using FlowBoardAPI.Features.Boards.Chat;
using FlowBoardAPI.Features.Tasks;
using FlowBoardAPI.Features.Tasks.PatchTask;
using FlowBoardAPI.Infrastructure;
using FlowBoardAPI.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBoardAPI.Tests;

public class ToolInputTests
{
    [Theory]
    [InlineData("""{"id": 3}""", 3)]
    [InlineData("""{"id": "3"}""", 3)]
    [InlineData("""{"id": " 42 "}""", 42)]
    [InlineData("""{"id": 7.0}""", 7)]
    public void TryGetInt_accepts_integers_in_any_reasonable_form(string json, int expected)
    {
        Assert.True(ToolInput.TryGetInt(JsonNode.Parse(json), "id", out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("""{"id": "abc"}""")]
    [InlineData("""{"id": 3.5}""")]
    [InlineData("""{"id": null}""")]
    [InlineData("""{"id": [1]}""")]
    [InlineData("""{}""")]
    public void TryGetInt_rejects_everything_else_without_throwing(string json)
        => Assert.False(ToolInput.TryGetInt(JsonNode.Parse(json), "id", out _));

    [Fact]
    public void GetString_converts_scalars_and_ignores_objects()
    {
        var input = JsonNode.Parse("""{"a": "text", "b": 5, "c": {"x": 1}}""");
        Assert.Equal("text", ToolInput.GetString(input, "a"));
        Assert.Equal("5", ToolInput.GetString(input, "b"));
        Assert.Null(ToolInput.GetString(input, "c"));
        Assert.Null(ToolInput.GetString(input, "missing"));
    }
}

public class PriorityParserTests
{
    [Theory]
    [InlineData("High", Priority.High)]
    [InlineData("critical", Priority.Critical)]
    [InlineData(" low ", Priority.Low)]
    public void Accepts_enum_names_case_insensitively(string value, Priority expected)
    {
        Assert.True(PriorityParser.TryParse(value, out var priority));
        Assert.Equal(expected, priority);
    }

    [Theory]
    [InlineData("7")]
    [InlineData("1")]
    [InlineData("Urgent")]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_numbers_unknown_names_and_blanks(string? value)
        => Assert.False(PriorityParser.TryParse(value, out _));
}

public class ChatTurnStateTests
{
    [Fact]
    public void Tool_calls_are_capped()
    {
        var state = new ChatTurnState(AiLimits.MaxToolCallsPerTurn);
        for (var i = 0; i < AiLimits.MaxToolCallsPerTurn; i++) Assert.True(state.TryConsumeToolCall());
        Assert.False(state.TryConsumeToolCall());
        Assert.Equal(AiLimits.MaxToolCallsPerTurn, state.ToolCallsUsed);
    }
}

public class ChatContextBuilderTests
{
    private static Board BoardWith(int taskCount)
    {
        var column = new Column { Id = 1, Name = "To Do", Order = 0, BoardId = 1 };
        for (var i = 1; i <= taskCount; i++)
            column.Tasks.Add(new TaskItem { Id = i, Title = $"Task {i} " + new string('x', 100), ColumnId = 1, CreatedAt = DateTime.UtcNow.AddMinutes(-i) });
        return new Board { Id = 1, Name = "FlowBoard", Columns = [column] };
    }

    [Fact]
    public void Small_board_is_listed_in_full()
    {
        var snapshot = ChatContextBuilder.Build(BoardWith(3));

        Assert.Equal(3, snapshot.ListedTasks);
        Assert.Equal(0, snapshot.OmittedTasks);
        Assert.Contains("lists all 3 task(s)", ChatContextBuilder.BuildSystemPrompt(snapshot));
    }

    [Fact]
    public void Large_board_is_capped_and_says_how_many_tasks_are_missing()
    {
        var snapshot = ChatContextBuilder.Build(BoardWith(500));
        var prompt = ChatContextBuilder.BuildSystemPrompt(snapshot);

        Assert.True(snapshot.TasksText.Length <= AiLimits.ChatContextTasksMaxChars);
        Assert.True(snapshot.OmittedTasks > 0);
        Assert.Contains($"{snapshot.OmittedTasks} more are not shown", prompt);
        Assert.DoesNotContain("full task list", prompt);
    }
}

public class ClientIpTests
{
    [Fact]
    public void IPv6_addresses_are_grouped_by_64_bit_prefix()
    {
        var a = ClientIp.Normalize(IPAddress.Parse("2001:db8:1:2:aaaa::1"));
        var b = ClientIp.Normalize(IPAddress.Parse("2001:db8:1:2:bbbb::9"));
        Assert.Equal(a, b);
        Assert.EndsWith("/64", a);
    }

    [Fact]
    public void IPv4_mapped_addresses_are_unwrapped()
        => Assert.Equal("203.0.113.7", ClientIp.Normalize(IPAddress.Parse("::ffff:203.0.113.7")));
}

public class StreamUsageTests
{
    [Fact]
    public void Takes_input_from_message_start_and_cumulative_output_from_deltas()
    {
        var usage = new StreamUsage();
        usage.Observe(new MessageResponse { StreamStartMessage = new StreamMessage { Usage = new Usage { InputTokens = 1200, OutputTokens = 1 } } });
        usage.Observe(new MessageResponse { Delta = new Delta { Text = "Hello" } });
        usage.Observe(new MessageResponse { Usage = new Usage { OutputTokens = 85 } });

        Assert.Equal(1200, usage.InputTokens(promptChars: 999_999));
        Assert.Equal(85, usage.OutputTokens);
        Assert.False(usage.UsedEstimate);
    }

    [Fact]
    public void Estimates_from_characters_when_no_usage_is_reported()
    {
        var usage = new StreamUsage();
        usage.Observe(new MessageResponse { Delta = new Delta { Text = new string('a', 300) } });

        Assert.True(usage.UsedEstimate);
        Assert.True(usage.InputTokens(promptChars: 3000) >= 1000);
        Assert.True(usage.OutputTokens >= 100);
    }

    [Fact]
    public void Nothing_is_counted_when_the_stream_never_started()
    {
        var usage = new StreamUsage();
        Assert.Equal(0, usage.InputTokens(promptChars: 3000));
        Assert.Equal(0, usage.OutputTokens);
    }
}

public sealed class AiBudgetTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly FixedTime _time = new(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly AiBudgetOptions _options = new() { DailyInputTokens = 1000, DailyOutputTokens = 100 };

    public void Dispose() => _host.Dispose();

    private AiBudget Budget(AppDbContext db) => new(db, _options, _time);

    [Fact]
    public async Task Usage_accumulates_across_calls()
    {
        await Budget(_host.NewDb()).RecordAsync(300, 20, CancellationToken.None);
        await Budget(_host.NewDb()).RecordAsync(200, 30, CancellationToken.None);

        var row = _host.NewDb().AiUsageDays.AsNoTracking().Single();
        Assert.Equal(new DateOnly(2026, 11, 27), row.Date);
        Assert.Equal(500, row.InputTokens);
        Assert.Equal(50, row.OutputTokens);
    }

    [Fact]
    public async Task Budget_is_exhausted_when_either_limit_is_reached()
    {
        var budget = Budget(_host.NewDb());
        Assert.False(await budget.IsExhaustedAsync(CancellationToken.None));

        await budget.RecordAsync(10, 100, CancellationToken.None);
        Assert.True(await Budget(_host.NewDb()).IsExhaustedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Budget_resets_on_the_next_utc_day()
    {
        await Budget(_host.NewDb()).RecordAsync(5000, 5000, CancellationToken.None);
        Assert.True(await Budget(_host.NewDb()).IsExhaustedAsync(CancellationToken.None));

        _time.Now = _time.Now.AddDays(1);
        Assert.False(await Budget(_host.NewDb()).IsExhaustedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Many_recordings_add_up_without_losing_tokens()
    {
        // Note: Microsoft.Data.Sqlite runs these one after another, so this checks the increment path,
        // not a true race between replicas (that path is the DbUpdateException fallback in AiBudget.RecordAsync).
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Budget(_host.NewDb()).RecordAsync(10, 1, CancellationToken.None)));

        var row = _host.NewDb().AiUsageDays.AsNoTracking().Single();
        Assert.Equal(100, row.InputTokens);
        Assert.Equal(10, row.OutputTokens);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

public sealed class PatchTaskTests : IDisposable
{
    private readonly TestHost _host = new();

    public void Dispose() => _host.Dispose();

    private async Task Patch(PatchTaskCommand command)
    {
        using var scope = _host.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IMediator>().Send(command);
    }

    private TaskItem Load(int id) => _host.NewDb().Tasks.AsNoTracking().Single(t => t.Id == id);

    [Fact]
    public async Task Omitted_fields_keep_their_values()
    {
        var id = _host.AddTask("Title", description: "Description", priority: Priority.Critical);

        await Patch(new PatchTaskCommand("Renamed", null, null, id));

        var task = Load(id);
        Assert.Equal("Renamed", task.Title);
        Assert.Equal("Description", task.Description);
        Assert.Equal(Priority.Critical, task.Priority);
    }

    [Fact]
    public async Task Empty_description_clears_it()
    {
        var id = _host.AddTask("Title", description: "Description");

        await Patch(new PatchTaskCommand(null, "", null, id));

        Assert.Null(Load(id).Description);
    }

    [Theory]
    [InlineData(null, null, "7")]
    [InlineData(null, null, "Urgent")]
    [InlineData("  ", null, null)]
    public void Invalid_values_fail_validation(string? title, string? description, string? priority)
    {
        var command = new PatchTaskCommand(title, description, priority, 1);
        var results = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(command, new ValidationContext(command), results, validateAllProperties: true));
    }
}
