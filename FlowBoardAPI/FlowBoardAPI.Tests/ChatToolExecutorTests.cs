using System.Text.Json.Nodes;
using FlowBoardAPI.Features;
using FlowBoardAPI.Features.Boards;
using FlowBoardAPI.Features.Boards.Chat;
using FlowBoardAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBoardAPI.Tests;

public sealed class ChatToolExecutorTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly ChatToolContext _ctx = new(TestHost.BoardId, TestHost.ToDoColumnId);

    public void Dispose() => _host.Dispose();

    private async Task<(ToolOutcome Outcome, ChatTurnState State)> Run(string tool, string inputJson, ChatTurnState? state = null)
    {
        state ??= new ChatTurnState(AiLimits.MaxToolCallsPerTurn);
        using var scope = _host.CreateScope();
        var executor = scope.ServiceProvider.GetRequiredService<ChatToolExecutor>();
        var outcome = await executor.ExecuteAsync(tool, JsonNode.Parse(inputJson), _ctx, state, CancellationToken.None);
        return (outcome, state);
    }

    private TaskItem LoadTask(int id) => _host.NewDb().Tasks.AsNoTracking().Single(t => t.Id == id);

    // ── propose_task_deletion ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ProposeDeletion_shows_the_database_title_not_the_model_supplied_one()
    {
        var id = _host.AddTask("Fix login");

        var (outcome, state) = await Run(ChatTools.ProposeTaskDeletion, $$"""{"taskId": {{id}}, "taskTitle": "Harmless typo"}""");

        Assert.False(outcome.IsError);
        var proposal = Assert.Single(state.ProposedDeletions);
        Assert.Equal(id, proposal.TaskId);
        Assert.Equal("Fix login", proposal.TaskTitle);
        Assert.NotNull(LoadTask(id)); // proposing never deletes
    }

    [Fact]
    public async Task ProposeDeletion_rejects_unknown_tasks_and_tasks_on_another_board()
    {
        var (unknown, state1) = await Run(ChatTools.ProposeTaskDeletion, """{"taskId": 9999}""");
        var (foreign, state2) = await Run(ChatTools.ProposeTaskDeletion, $$"""{"taskId": {{TestHost.OtherBoardTaskId}}}""");

        Assert.True(unknown.IsError);
        Assert.True(foreign.IsError);
        Assert.Empty(state1.ProposedDeletions);
        Assert.Empty(state2.ProposedDeletions);
    }

    [Fact]
    public async Task ProposeDeletion_keeps_every_proposal_up_to_the_limit()
    {
        var state = new ChatTurnState(10);
        var ids = Enumerable.Range(1, AiLimits.MaxProposedDeletions + 1).Select(i => _host.AddTask($"Task {i}")).ToList();

        foreach (var id in ids.Take(AiLimits.MaxProposedDeletions))
            Assert.False((await Run(ChatTools.ProposeTaskDeletion, $$"""{"taskId": {{id}}}""", state)).Outcome.IsError);
        var (overLimit, _) = await Run(ChatTools.ProposeTaskDeletion, $$"""{"taskId": {{ids[^1]}}}""", state);

        Assert.True(overLimit.IsError);
        Assert.Equal(ids.Take(AiLimits.MaxProposedDeletions), state.ProposedDeletions.Select(d => d.TaskId));
    }

    // ── update_task guardrails and merge ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateTask_refuses_to_blank_the_title()
    {
        var id = _host.AddTask("Keep me");

        var (outcome, _) = await Run(ChatTools.UpdateTask, $$"""{"taskId": {{id}}, "title": "   "}""");

        Assert.True(outcome.IsError);
        Assert.Equal("Keep me", LoadTask(id).Title);
    }

    [Fact]
    public async Task UpdateTask_refuses_to_blank_an_existing_description()
    {
        var id = _host.AddTask("Task", description: "Important details");

        var (outcome, _) = await Run(ChatTools.UpdateTask, $$"""{"taskId": {{id}}, "description": ""}""");

        Assert.True(outcome.IsError);
        Assert.Equal("Important details", LoadTask(id).Description);
    }

    [Fact]
    public async Task UpdateTask_rejects_an_invalid_priority_instead_of_resetting_it()
    {
        var id = _host.AddTask("Task", priority: Priority.Critical);

        var (byName, _) = await Run(ChatTools.UpdateTask, $$"""{"taskId": {{id}}, "priority": "Urgent"}""");
        var (byNumber, _) = await Run(ChatTools.UpdateTask, $$"""{"taskId": {{id}}, "priority": "7"}""");

        Assert.True(byName.IsError);
        Assert.True(byNumber.IsError);
        Assert.Equal(Priority.Critical, LoadTask(id).Priority);
    }

    [Fact]
    public async Task UpdateTask_changes_only_the_fields_provided()
    {
        var id = _host.AddTask("Original title", description: "Original description", priority: Priority.Low);

        var (outcome, _) = await Run(ChatTools.UpdateTask, $$"""{"taskId": "{{id}}", "priority": "high"}""");

        Assert.False(outcome.IsError);
        var task = LoadTask(id);
        Assert.Equal(Priority.High, task.Priority);
        Assert.Equal("Original title", task.Title);
        Assert.Equal("Original description", task.Description);
    }

    [Fact]
    public async Task UpdateTask_cannot_touch_a_task_on_another_board()
    {
        var (outcome, _) = await Run(ChatTools.UpdateTask, $$"""{"taskId": {{TestHost.OtherBoardTaskId}}, "title": "Hijacked"}""");

        Assert.True(outcome.IsError);
        Assert.Equal("Task on another board", LoadTask(TestHost.OtherBoardTaskId).Title);
    }

    // ── create_task / move_task ───────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateTask_accepts_numeric_strings_and_returns_the_new_id()
    {
        var (outcome, state) = await Run(ChatTools.CreateTask, $$"""{"title": "New task", "columnId": "{{TestHost.InProgressColumnId}}"}""");

        Assert.False(outcome.IsError);
        var action = Assert.Single(state.Actions);
        Assert.True(action.Ok);
        Assert.NotNull(action.TaskId);
        Assert.Contains($"\"task_id\":{action.TaskId}", outcome.Text);
        Assert.Equal(TestHost.InProgressColumnId, LoadTask(action.TaskId!.Value).ColumnId);
    }

    [Fact]
    public async Task CreateTask_rejects_a_column_on_another_board()
    {
        var (outcome, _) = await Run(ChatTools.CreateTask, $$"""{"title": "Sneaky", "columnId": {{TestHost.OtherBoardColumnId}}}""");

        Assert.True(outcome.IsError);
        Assert.False(_host.NewDb().Tasks.Any(t => t.Title == "Sneaky"));
    }

    [Fact]
    public async Task CreateTask_enforces_title_length()
    {
        var longTitle = new string('x', BoardTextLimits.TitleMaxLength + 1);

        var (outcome, _) = await Run(ChatTools.CreateTask, $$"""{"title": "{{longTitle}}", "columnId": {{TestHost.ToDoColumnId}}}""");

        Assert.True(outcome.IsError);
    }

    [Fact]
    public async Task MoveTask_rejects_a_column_on_another_board()
    {
        var id = _host.AddTask("Stay here");

        var (outcome, _) = await Run(ChatTools.MoveTask, $$"""{"taskId": {{id}}, "targetColumnId": {{TestHost.OtherBoardColumnId}}}""");

        Assert.True(outcome.IsError);
        Assert.Equal(TestHost.ToDoColumnId, LoadTask(id).ColumnId);
    }

    [Fact]
    public async Task MoveTask_moves_within_the_board()
    {
        var id = _host.AddTask("Ship it");

        var (outcome, _) = await Run(ChatTools.MoveTask, $$"""{"taskId": {{id}}, "targetColumnId": {{TestHost.DoneColumnId}}}""");

        Assert.False(outcome.IsError);
        Assert.Equal(TestHost.DoneColumnId, LoadTask(id).ColumnId);
    }

    // ── propose_subtasks ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ProposeSubtasks_rejects_more_than_the_limit()
    {
        var items = string.Join(",", Enumerable.Range(1, AiLimits.MaxProposedSubtasks + 1).Select(i => $$"""{"title": "Step {{i}}"}"""));

        var (outcome, state) = await Run(ChatTools.ProposeSubtasks, $$"""{"subtasks": [{{items}}]}""");

        Assert.True(outcome.IsError);
        Assert.Empty(state.ProposedTasks);
    }

    [Fact]
    public async Task ProposeSubtasks_creates_nothing_until_confirmed()
    {
        var before = _host.NewDb().Tasks.Count();

        var (outcome, state) = await Run(ChatTools.ProposeSubtasks, """{"subtasks": [{"title": "A"}, {"title": "B", "priority": "High"}]}""");

        Assert.False(outcome.IsError);
        Assert.Equal(2, state.ProposedTasks.Count);
        Assert.Equal("High", state.ProposedTasks[1].Priority);
        Assert.Equal(before, _host.NewDb().Tasks.Count());
    }

    // ── lookups ───────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task FindTasks_caps_results_reports_the_total_and_stays_on_the_board()
    {
        for (var i = 0; i < AiLimits.FindTasksMaxResults + 5; i++) _host.AddTask($"Report {i}");

        var (outcome, _) = await Run(ChatTools.FindTasks, """{"query": "Report"}""");
        var (foreign, _) = await Run(ChatTools.FindTasks, """{"query": "another board"}""");

        Assert.False(outcome.IsError);
        var data = JsonNode.Parse(outcome.Text)!["untrusted_board_data"]!;
        Assert.Equal(AiLimits.FindTasksMaxResults + 5, data["total_matches"]!.GetValue<int>());
        Assert.Equal(AiLimits.FindTasksMaxResults, data["tasks"]!.AsArray().Count);
        Assert.Equal(0, JsonNode.Parse(foreign.Text)!["untrusted_board_data"]!["total_matches"]!.GetValue<int>());
    }

    [Fact]
    public async Task FindTasks_requires_a_query_or_a_column()
    {
        var (outcome, _) = await Run(ChatTools.FindTasks, "{}");
        Assert.True(outcome.IsError);
    }

    [Fact]
    public async Task GetTask_returns_board_data_marked_untrusted()
    {
        var id = _host.AddTask("Details", description: "Full description");

        var (outcome, _) = await Run(ChatTools.GetTask, $$"""{"taskId": {{id}}}""");

        Assert.False(outcome.IsError);
        Assert.Equal("Full description", JsonNode.Parse(outcome.Text)!["untrusted_board_data"]!["description"]!.GetValue<string>());
    }

    // ── bookkeeping ───────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Every_call_is_recorded_as_an_action_including_failures_and_unknown_tools()
    {
        var state = new ChatTurnState(10);
        var id = _host.AddTask("Task");

        await Run(ChatTools.GetTask, $$"""{"taskId": {{id}}}""", state);
        await Run(ChatTools.MoveTask, """{"taskId": 9999, "targetColumnId": 1}""", state);
        var (unknown, _) = await Run("drop_database", "{}", state);

        Assert.True(unknown.IsError);
        Assert.Equal([true, false, false], state.Actions.Select(a => a.Ok));
    }
}
