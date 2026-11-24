using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Anthropic.SDK;
using FlowBoardAPI.Behaviors;
using FlowBoardAPI.Data;
using FlowBoardAPI.Features.Boards;
using FlowBoardAPI.Hubs;
using MediatR;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));

builder.Services.AddSingleton(new AnthropicClient(
    new APIAuthentication(builder.Configuration["Anthropic:ApiKey"]!)));

builder.Services.AddScoped<FlowBoardAPI.Features.Boards.Chat.ChatStreamHandler>();

builder.Services.AddSignalR();

// Cost guard for endpoints that call the Anthropic API (chat, summary). The API has no auth yet
// and is publicly reachable through the frontend's nginx proxy, so without this anyone could run
// up the Anthropic bill. The limit is global (not per-IP) on purpose: behind nginx + Azure envoy
// the client IP is either the proxy's or a spoofable X-Forwarded-For value, and a global ceiling
// bounds worst-case spend regardless of how many clients an attacker uses.
// Two layers: a per-minute burst limit (endpoint policy) and a daily ceiling (global limiter that only
// applies to endpoints carrying the AI policy). Counters are in-memory: they reset on restart and are
// per replica — the Anthropic Console spend limit remains the hard backstop.
var aiRequestsPerMinute = builder.Configuration.GetValue("RateLimiting:AiRequestsPerMinute", AiLimits.DefaultRequestsPerMinute);
var aiRequestsPerDay = builder.Configuration.GetValue("RateLimiting:AiRequestsPerDay", AiLimits.DefaultRequestsPerDay);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter(RateLimitPolicies.Ai, o =>
    {
        o.PermitLimit = aiRequestsPerMinute;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var isAiEndpoint = context.GetEndpoint()?.Metadata
            .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == RateLimitPolicies.Ai;

        return isAiEndpoint
            ? RateLimitPartition.GetFixedWindowLimiter("ai-daily", _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = aiRequestsPerDay,
                Window = TimeSpan.FromDays(1),
                QueueLimit = 0,
            })
            : RateLimitPartition.GetNoLimiter("non-ai");
    });
});

builder.Services.AddCors(options =>
    options.AddPolicy("FrontendPolicy", policy =>
    {
        var origins = builder.Configuration.GetSection("AllowedCorsOrigins").Get<string[]>()
            ?? new[] { "http://localhost:5173" };
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    }));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    await DbSeeder.SeedAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("FrontendPolicy");
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapHub<BoardHub>("/hubs/board");

app.Run();

public static class RateLimitPolicies
{
    public const string Ai = "ai";
}
