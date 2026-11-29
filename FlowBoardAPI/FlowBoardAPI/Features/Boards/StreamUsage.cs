using Anthropic.SDK.Messaging;

namespace FlowBoardAPI.Features.Boards;

/// <summary>
/// Collects token usage from one streamed Claude response for the daily budget.
/// The API reports input tokens in message_start and cumulative output tokens in message_delta; the SDK surfaces
/// them on different properties depending on the event, so every place is observed and the maximum kept.
/// If the SDK reports nothing (format change), usage is estimated from character counts so the budget still advances.
/// </summary>
public sealed class StreamUsage
{
    // Conservative for Claude Haiku 5.5: its tokenizer counts ~30% more tokens per character than Haiku 4.5,
    // and thinking text is not returned (only its signature), so observed output characters undercount.
    private const int CharsPerTokenEstimate = 2;

    public long ReportedInputTokens { get; private set; }
    public long ReportedOutputTokens { get; private set; }
    public long ObservedOutputChars { get; private set; }
    public bool SawAnyEvent { get; private set; }

    public void Observe(MessageResponse response)
    {
        SawAnyEvent = true;
        Take(response.StreamStartMessage?.Usage);
        Take(response.Usage);
        Take(response.Delta?.Usage);

        ObservedOutputChars += (response.Delta?.Text?.Length ?? 0)
            + (response.Delta?.PartialJson?.Length ?? 0)
            + (response.Delta?.Thinking?.Length ?? 0);
    }

    /// <param name="promptChars">Approximate size of everything sent in the request (system prompt, tools, messages).</param>
    public long InputTokens(long promptChars)
        => ReportedInputTokens > 0 ? ReportedInputTokens
         : SawAnyEvent ? promptChars / CharsPerTokenEstimate + 1
         : 0;

    public long OutputTokens
        => ReportedOutputTokens > 0 ? ReportedOutputTokens
         : ObservedOutputChars > 0 ? ObservedOutputChars / CharsPerTokenEstimate + 1
         : 0;

    public bool UsedEstimate => SawAnyEvent && (ReportedInputTokens == 0 || (ReportedOutputTokens == 0 && ObservedOutputChars > 0));

    private void Take(Usage? usage)
    {
        if (usage is null) return;
        // Cache reads/writes are billed too (at different rates); counting them in full keeps the budget conservative.
        var input = (long)usage.InputTokens + usage.CacheCreationInputTokens + usage.CacheReadInputTokens;
        ReportedInputTokens = Math.Max(ReportedInputTokens, input);
        ReportedOutputTokens = Math.Max(ReportedOutputTokens, usage.OutputTokens);
    }
}
