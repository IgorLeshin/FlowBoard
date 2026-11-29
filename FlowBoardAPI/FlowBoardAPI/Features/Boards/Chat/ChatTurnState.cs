namespace FlowBoardAPI.Features.Boards.Chat;

/// <summary>Everything one chat message accumulates across the steps of the tool loop.</summary>
public sealed class ChatTurnState(int maxToolCalls)
{
    public int ToolCallsUsed { get; private set; }

    /// <summary>
    /// Must be called for every tool_use block before it runs — including lookups, unknown tools and calls that will fail.
    /// Failed calls make the model retry, and every retry is another paid Claude call, so they have to count.
    /// </summary>
    public bool TryConsumeToolCall()
    {
        if (ToolCallsUsed >= maxToolCalls) return false;
        ToolCallsUsed++;
        return true;
    }

    public List<ProposedTaskDto> ProposedTasks { get; } = [];
    public List<ProposedDeletionDto> ProposedDeletions { get; } = [];
    public List<ChatActionDto> Actions { get; } = [];
}
