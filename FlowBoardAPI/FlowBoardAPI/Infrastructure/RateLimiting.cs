using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using FlowBoardAPI.Features.Boards;
using Microsoft.AspNetCore.RateLimiting;

namespace FlowBoardAPI.Infrastructure;

public static class RateLimitPolicies
{
    /// <summary>Endpoints that call the Anthropic API (chat, summary).</summary>
    public const string Ai = "ai";

    /// <summary>Endpoints that change the board.</summary>
    public const string Writes = "writes";
}

/// <summary>
/// Client identity for per-client rate limits.
/// nginx (FlowBoardUI/nginx.conf*) resolves the real client address from X-Forwarded-For and always overwrites
/// X-Real-IP with it, so behind nginx the header cannot be forged. When the API is called directly (local dev),
/// the socket address is used. If the proxy hop count is ever wrong, all clients fall into one bucket — the limits
/// then behave like a stricter global limit rather than becoming bypassable.
/// A client that can reach the API directly can still forge X-Real-IP, but the global limits and the daily token
/// budget still apply to it.
/// </summary>
public static class ClientIp
{
    public static string Get(HttpContext context)
    {
        var header = context.Request.Headers["X-Real-IP"].ToString();
        if (IPAddress.TryParse(header, out var fromProxy)) return Normalize(fromProxy);
        return context.Connection.RemoteIpAddress is { } remote ? Normalize(remote) : "unknown";
    }

    /// <summary>IPv6 clients are grouped by /64, since a single host can rotate through its whole /64 prefix.</summary>
    public static string Normalize(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (ip.AddressFamily != AddressFamily.InterNetworkV6) return ip.ToString();

        var bytes = ip.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }
}

public static class RateLimitingSetup
{
    /// <summary>
    /// AI endpoints pass four limits, cheapest-to-hit first: per-client per minute, per-client per day, global per day
    /// (global limiter chain) and global per minute (the "ai" endpoint policy). Per-client limits come first so a client
    /// that is already over its own limit is rejected before it consumes global permits.
    /// Counters are in memory: they reset on restart and are per replica (the API is pinned to one replica).
    /// The real spend ceiling is the daily token budget (AiBudget), which is stored in SQL.
    /// </summary>
    public static IServiceCollection AddFlowBoardRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        var perMinute = section.GetValue("AiRequestsPerMinute", AiLimits.DefaultRequestsPerMinute);
        var perDay = section.GetValue("AiRequestsPerDay", AiLimits.DefaultRequestsPerDay);
        var perClientPerMinute = section.GetValue("AiRequestsPerMinutePerClient", AiLimits.DefaultRequestsPerMinutePerClient);
        var perClientPerDay = section.GetValue("AiRequestsPerDayPerClient", AiLimits.DefaultRequestsPerDayPerClient);
        var writesPerClientPerMinute = section.GetValue("WritesPerMinutePerClient", AiLimits.DefaultWritesPerMinutePerClient);

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
                await context.HttpContext.Response.WriteAsJsonAsync(new { message = "Too many requests. Please try again later." }, ct);

            options.AddFixedWindowLimiter(RateLimitPolicies.Ai, o =>
            {
                o.PermitLimit = perMinute;
                o.Window = TimeSpan.FromMinutes(1);
                o.QueueLimit = 0;
            });

            options.AddPolicy(RateLimitPolicies.Writes, context =>
                RateLimitPartition.GetFixedWindowLimiter($"writes:{ClientIp.Get(context)}", _ => FixedWindow(writesPerClientPerMinute, TimeSpan.FromMinutes(1))));

            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                AiOnly(context => $"ai-client-minute:{ClientIp.Get(context)}", perClientPerMinute, TimeSpan.FromMinutes(1)),
                AiOnly(context => $"ai-client-day:{ClientIp.Get(context)}", perClientPerDay, TimeSpan.FromDays(1)),
                AiOnly(_ => "ai-global-day", perDay, TimeSpan.FromDays(1)));
        });
    }

    private static PartitionedRateLimiter<HttpContext> AiOnly(Func<HttpContext, string> key, int permitLimit, TimeSpan window)
        => PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsAiEndpoint(context)
                ? RateLimitPartition.GetFixedWindowLimiter(key(context), _ => FixedWindow(permitLimit, window))
                : RateLimitPartition.GetNoLimiter("not-ai"));

    private static bool IsAiEndpoint(HttpContext context)
        => context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == RateLimitPolicies.Ai;

    private static FixedWindowRateLimiterOptions FixedWindow(int permitLimit, TimeSpan window) => new()
    {
        PermitLimit = permitLimit,
        Window = window,
        QueueLimit = 0
    };
}
