using FlowBoardAPI.Data;
using FlowBoardAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Boards;

/// <summary>Daily Anthropic token ceiling. Bound from the "AiBudget" configuration section.</summary>
public class AiBudgetOptions
{
    public long DailyInputTokens { get; set; } = AiLimits.DefaultDailyInputTokens;
    public long DailyOutputTokens { get; set; } = AiLimits.DefaultDailyOutputTokens;
}

public interface IAiBudget
{
    /// <summary>True when today's input or output token usage has reached its daily limit.</summary>
    Task<bool> IsExhaustedAsync(CancellationToken ct);

    /// <summary>Adds the tokens reported by one Claude response to today's usage.</summary>
    Task RecordAsync(long inputTokens, long outputTokens, CancellationToken ct);
}

/// <summary>
/// Hard daily cap on Claude spend. The rate limiter counts HTTP requests, but one chat request can cost
/// ~15× another, so the real ceiling has to be measured in tokens.
/// Callers check <see cref="IsExhaustedAsync"/> before every Claude call and record usage after it, so the budget
/// can be overshot by at most the cost of the calls already in flight when it runs out.
/// </summary>
public class AiBudget(AppDbContext db, AiBudgetOptions options, TimeProvider time) : IAiBudget
{
    public const string ExhaustedMessage = "The daily AI budget has been used up. AI features will be available again tomorrow (UTC).";

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public async Task<bool> IsExhaustedAsync(CancellationToken ct)
    {
        var today = Today;
        var usage = await db.AiUsageDays.AsNoTracking()
            .Where(d => d.Date == today)
            .Select(d => new { d.InputTokens, d.OutputTokens })
            .FirstOrDefaultAsync(ct);

        return usage is not null
            && (usage.InputTokens >= options.DailyInputTokens || usage.OutputTokens >= options.DailyOutputTokens);
    }

    public async Task RecordAsync(long inputTokens, long outputTokens, CancellationToken ct)
    {
        if (inputTokens <= 0 && outputTokens <= 0) return;
        var today = Today;

        // Atomic increment: concurrent requests must not overwrite each other's usage.
        if (await IncrementAsync(today, inputTokens, outputTokens, ct) > 0) return;

        var row = new AiUsageDay { Date = today, InputTokens = inputTokens, OutputTokens = outputTokens };
        db.AiUsageDays.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Another request inserted today's row first — fall back to incrementing it.
            db.Entry(row).State = EntityState.Detached;
            await IncrementAsync(today, inputTokens, outputTokens, ct);
            return;
        }
        db.Entry(row).State = EntityState.Detached;
    }

    private Task<int> IncrementAsync(DateOnly day, long input, long output, CancellationToken ct) =>
        db.AiUsageDays
            .Where(d => d.Date == day)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.InputTokens, d => d.InputTokens + input)
                .SetProperty(d => d.OutputTokens, d => d.OutputTokens + output), ct);
}
