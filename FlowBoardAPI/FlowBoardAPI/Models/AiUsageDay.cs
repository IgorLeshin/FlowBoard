namespace FlowBoardAPI.Models;

/// <summary>
/// Anthropic token usage for one UTC day. Backs the daily AI token budget (see Features/Boards/AiBudget.cs).
/// Stored in SQL rather than in memory so the budget survives restarts and is shared by all API replicas.
/// </summary>
public class AiUsageDay
{
    public DateOnly Date { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
}
