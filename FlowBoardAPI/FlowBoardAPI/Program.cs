using System.Text.Json.Serialization;
using Anthropic.SDK;
using FlowBoardAPI.Behaviors;
using FlowBoardAPI.Data;
using FlowBoardAPI.Features.Boards;
using FlowBoardAPI.Features.Boards.Chat;
using FlowBoardAPI.Hubs;
using FlowBoardAPI.Infrastructure;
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

// AI cost guards. The API has no auth yet and is publicly reachable through the frontend's nginx proxy, so anyone
// can call the AI endpoints. See docs/PUBLIC_LAUNCH.md — authentication is required before a public launch.
//   1. Request rate limits (in memory): Infrastructure/RateLimiting.cs
//   2. Daily token budget (SQL, shared across replicas, survives restarts): Features/Boards/AiBudget.cs
//   3. Spend limit on the Anthropic Console workspace — the hard backstop outside this app.
builder.Services.AddFlowBoardRateLimiting(builder.Configuration);
builder.Services.AddSingleton(builder.Configuration.GetSection("AiBudget").Get<AiBudgetOptions>() ?? new AiBudgetOptions());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAiBudget, AiBudget>();

builder.Services.AddScoped<ChatToolExecutor>();
builder.Services.AddScoped<ChatStreamHandler>();

builder.Services.AddSignalR();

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
