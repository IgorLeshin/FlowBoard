namespace FlowBoardAPI.Features.Boards;

/// <summary>
/// Cost guards for every code path that calls the Anthropic API. Together with the rate limits (Infrastructure/RateLimiting.cs)
/// and the daily token budget (AiBudget.cs) they bound worst-case spend:
/// requests/day × Claude calls per request × tokens per call — and the token budget caps the product directly.
/// </summary>
public static class AiLimits
{
    // ── Model ────────────────────────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Claude Haiku 5.5: $0.10 / $0.50 per million input / output tokens for prompts up to 100K tokens (every prompt
    /// here is far smaller). Its tokenizer counts about 30% more tokens than Haiku 4.5 for the same text.
    /// The bare ID is used because the pinned Anthropic.SDK has no constant for it.
    /// </summary>
    public const string Model = "claude-haiku-5-5";

    /// <summary>
    /// Haiku 5.5 always runs adaptive thinking (the SDK cannot turn it off); "low" keeps thinking short for chat and
    /// summaries. Thinking tokens are billed as output and count toward max_tokens and the daily output budget.
    /// </summary>
    public const Anthropic.SDK.Messaging.ThinkingEffort Effort = Anthropic.SDK.Messaging.ThinkingEffort.low;

    /// <summary>Per-call output cap for chat steps (thinking + text + tool input).</summary>
    public const int ChatMaxOutputTokens = 4_096;

    /// <summary>Per-call output cap for the board summary (thinking + text).</summary>
    public const int SummaryMaxOutputTokens = 2_048;

    // ── Request rate limits (defaults for the "RateLimiting" config section) ─────────────────────────────
    /// <summary>Global burst guard for all AI endpoints combined, per minute.</summary>
    public const int DefaultRequestsPerMinute = 20;

    /// <summary>Global daily ceiling on Claude-backed requests.</summary>
    public const int DefaultRequestsPerDay = 300;

    /// <summary>Per-client burst guard, so one client cannot use the whole global quota.</summary>
    public const int DefaultRequestsPerMinutePerClient = 10;

    /// <summary>Per-client daily ceiling on Claude-backed requests.</summary>
    public const int DefaultRequestsPerDayPerClient = 100;

    /// <summary>Per-client limit on board writes (task/column create, update, move, delete, reorder).</summary>
    public const int DefaultWritesPerMinutePerClient = 120;

    // ── Daily token budget (defaults for the "AiBudget" config section) ─────────────────────────────────
    /// <summary>About $0.10/day of input on Claude Haiku 5.5 ($0.10 per million input tokens).</summary>
    public const long DefaultDailyInputTokens = 1_000_000;

    /// <summary>About $0.075/day of output on Claude Haiku 5.5 ($0.50 per million output tokens, thinking included).</summary>
    public const long DefaultDailyOutputTokens = 150_000;

    // ── Chat loop ─────────────────────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Max tool executions per chat message, counting failed, unknown and lookup calls. Each tool round-trip is
    /// another Claude call, so this also caps Claude calls per request at MaxToolCallsPerTurn + 1.
    /// </summary>
    public const int MaxToolCallsPerTurn = 5;

    /// <summary>Max deletions the model may propose in one message (each needs its own confirmation click).</summary>
    public const int MaxProposedDeletions = 3;

    /// <summary>Max subtasks the model may propose in one message.</summary>
    public const int MaxProposedSubtasks = 10;

    // ── Chat context (system prompt) ──────────────────────────────────────────────────────────────────
    /// <summary>Total size of the column list in the chat system prompt.</summary>
    public const int ChatContextColumnsMaxChars = 3_000;

    /// <summary>Total size of the compact task list in the chat system prompt; the rest is counted, not listed.</summary>
    public const int ChatContextTasksMaxChars = 6_000;

    /// <summary>Task title length in the compact task list (full titles are available through get_task).</summary>
    public const int ChatContextTitleMaxChars = 120;

    // ── Lookup tool results (re-sent on every later step of the loop, so they must stay small) ─────────
    public const int FindTasksMaxResults = 10;
    public const int FindTasksQueryMaxChars = 100;
    public const int FindTasksDescriptionExcerptChars = 150;
    public const int GetTaskDescriptionMaxChars = 1_500;

    // ── Conversation history sent by the client ──────────────────────────────────────────────────────
    /// <summary>Max earlier messages (user and assistant combined) replayed to the model.</summary>
    public const int MaxHistoryMessages = 6;
    public const int MaxHistoryAssistantChars = 1_500;
    /// <summary>Lower than 3 × (2,000 + 1,500), so it really bounds the total; the client drops the oldest pairs to fit.</summary>
    public const int MaxHistoryTotalChars = 8_000;

    /// <summary>Request body limit for the chat endpoint (message + history easily fit; bigger bodies are rejected unread).</summary>
    public const int ChatRequestMaxBytes = 64 * 1024;

    // ── Board summary ─────────────────────────────────────────────────────────────────────────────────
    /// <summary>Total size of the board text sent for a summary; remaining tasks are counted, not listed.</summary>
    public const int SummaryContextMaxChars = 20_000;

    public static string Truncate(string text, int maxChars)
        => text.Length <= maxChars ? text : string.Concat(text.AsSpan(0, maxChars), "…");
}
