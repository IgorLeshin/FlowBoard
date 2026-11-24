namespace FlowBoardAPI.Features.Boards;

/// <summary>
/// Cost guards for every code path that calls the Anthropic API. Together with the rate limits in Program.cs
/// they bound worst-case spend: requests/day × Claude calls per request × tokens per call.
/// </summary>
public static class AiLimits
{
    /// <summary>Default for RateLimiting:AiRequestsPerMinute (burst guard).</summary>
    public const int DefaultRequestsPerMinute = 20;

    /// <summary>Default for RateLimiting:AiRequestsPerDay (hard daily ceiling on Claude-backed requests).</summary>
    public const int DefaultRequestsPerDay = 300;

    /// <summary>
    /// Max tool executions per chat message. Each tool round-trip is another Claude call, so this also
    /// caps Claude calls per request at MaxToolCallsPerTurn + 1.
    /// </summary>
    public const int MaxToolCallsPerTurn = 5;

    /// <summary>Per-task description excerpt included in the chat system prompt.</summary>
    public const int ChatContextDescriptionMaxChars = 300;

    /// <summary>Total size of the column list in the chat system prompt.</summary>
    public const int ChatContextColumnsMaxChars = 3_000;

    /// <summary>Total size of the board text sent for a summary; remaining tasks are counted, not listed.</summary>
    public const int SummaryContextMaxChars = 20_000;

    public static string Truncate(string text, int maxChars)
        => text.Length <= maxChars ? text : string.Concat(text.AsSpan(0, maxChars), "…");
}
