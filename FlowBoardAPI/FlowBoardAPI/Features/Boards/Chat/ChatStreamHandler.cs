using System.Text;
using System.Text.Json;
using Anthropic.SDK;
using Anthropic.SDK.Messaging;
using FlowBoardAPI.Data;
using Microsoft.EntityFrameworkCore;

namespace FlowBoardAPI.Features.Boards.Chat;

/// <summary>
/// The board chat: one Claude tool-use loop per user message, streamed to the client as Server-Sent Events.
/// Cost is bounded per message by <see cref="AiLimits.MaxToolCallsPerTurn"/> (Claude calls ≤ tool calls + 1),
/// the capped context and history, and per day by <see cref="IAiBudget"/>, which is checked before every Claude call.
/// </summary>
public class ChatStreamHandler(
    AppDbContext db,
    AnthropicClient anthropic,
    ChatToolExecutor toolExecutor,
    IAiBudget budget,
    ILogger<ChatStreamHandler> logger)
{
    private static readonly JsonSerializerOptions CamelCase = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private const string ServiceUnavailableMessage = "The AI service is unavailable right now. Please try again later.";

    public async Task StreamAsync(int boardId, ChatRequest request, HttpResponse httpResponse, CancellationToken ct)
    {
        httpResponse.Headers["Content-Type"] = "text/event-stream";
        httpResponse.Headers["Cache-Control"] = "no-cache";
        httpResponse.Headers["X-Accel-Buffering"] = "no";

        // Read-only snapshot: no tracking, so nothing in it can be flushed by a later SaveChanges in this scope.
        var board = await db.Boards.AsNoTracking()
            .Include(b => b.Columns)
                .ThenInclude(c => c.Tasks)
            .FirstOrDefaultAsync(b => b.Id == boardId, ct);

        if (board is null)
        {
            await WriteSse(httpResponse, "error", new { message = "Board not found" }, ct);
            return;
        }

        var snapshot = ChatContextBuilder.Build(board);
        var systemPrompt = ChatContextBuilder.BuildSystemPrompt(snapshot);
        var tools = ChatTools.Build();

        var messages = new List<Message>();
        foreach (var turn in request.History ?? [])
            messages.Add(new Message(turn.Role == "assistant" ? RoleType.Assistant : RoleType.User, turn.Text, null));
        messages.Add(new Message(RoleType.User, request.Message, null));

        // Approximate request size, used only if the SDK ever stops reporting token usage (see StreamUsage).
        long promptChars = systemPrompt.Length
            + JsonSerializer.Serialize(tools).Length
            + request.Message.Length
            + (request.History?.Sum(h => h.Text.Length) ?? 0);

        var parameters = new MessageParameters
        {
            Model = AiLimits.Model,
            MaxTokens = AiLimits.ChatMaxOutputTokens,
            // Thinking blocks (with their signatures) stay in the assistant message built from the stream below and
            // are sent back unchanged with the tool results; the conversation is append-only within a turn.
            Thinking = new ThinkingParameters { Type = ThinkingType.adaptive, Effort = AiLimits.Effort },
            System = [new SystemMessage(systemPrompt)],
            Tools = tools,
            Messages = messages,
            Stream = true
        };

        var toolContext = new ChatToolContext(boardId, snapshot.FirstColumnId);
        var state = new ChatTurnState(AiLimits.MaxToolCallsPerTurn);
        var text = new StringBuilder();
        string? notice = null;

        try
        {
            while (true)
            {
                if (await budget.IsExhaustedAsync(ct))
                {
                    notice = AiBudget.ExhaustedMessage;
                    break;
                }

                var outputs = new List<MessageResponse>();
                var usage = new StreamUsage();
                string? stopReason = null;
                var separatorPending = text.Length > 0;

                try
                {
                    await foreach (var res in anthropic.Messages.StreamClaudeMessageAsync(parameters, ct))
                    {
                        usage.Observe(res);
                        stopReason = res.Delta?.StopReason ?? stopReason;

                        if (res.Delta?.Text is { Length: > 0 } token)
                        {
                            // Text from separate steps of the loop is shown as separate paragraphs.
                            if (separatorPending)
                            {
                                token = "\n\n" + token;
                                separatorPending = false;
                            }
                            text.Append(token);
                            await WriteSse(httpResponse, "token", new { text = token }, ct);
                        }

                        outputs.Add(res);
                    }
                }
                finally
                {
                    // Recorded even when the client disconnects mid-stream: Anthropic bills what it already generated.
                    await RecordUsageAsync(usage, promptChars);
                }

                var assistantMessage = new Message(outputs);
                messages.Add(assistantMessage);
                promptChars += usage.ObservedOutputChars;

                if (stopReason == "refusal")
                {
                    // Haiku 5.5 safety classifiers can decline a request; there is no server-side fallback, and
                    // nothing in a declined reply is run.
                    notice = "The AI declined this request. Try rephrasing it.";
                    break;
                }

                if (stopReason == "max_tokens")
                {
                    // A tool call cut off mid-way has incomplete input, so it is never run — and never retried
                    // automatically, because a silent retry would be a hidden extra paid call.
                    notice = "The reply hit the length limit and was cut off. Any action it was still writing was not run.";
                    break;
                }

                var toolUses = assistantMessage.Content.OfType<ToolUseContent>().ToList();
                if (toolUses.Count == 0) break;

                var toolResults = new List<ContentBase>();
                var skipped = 0;
                foreach (var toolUse in toolUses)
                {
                    // Counted before running, for every call (failed and lookup calls included) — see ChatTurnState.
                    if (!state.TryConsumeToolCall())
                    {
                        skipped++;
                        state.Actions.Add(new ChatActionDto(toolUse.Name, null, false, "Skipped: limit of actions per message reached"));
                        continue;
                    }

                    await WriteSse(httpResponse, "tool_call", new { name = toolUse.Name }, ct);
                    var outcome = await toolExecutor.ExecuteAsync(toolUse.Name, toolUse.Input, toolContext, state, ct);

                    toolResults.Add(new ToolResultContent
                    {
                        ToolUseId = toolUse.Id,
                        Content = [new TextContent { Text = outcome.Text }],
                        IsError = outcome.IsError ? true : null
                    });
                    promptChars += outcome.Text.Length;
                }

                if (skipped > 0)
                {
                    notice = $"Reached the limit of {AiLimits.MaxToolCallsPerTurn} actions for one message, so {skipped} more action(s) were skipped. "
                        + "Check the board and send another message if more changes are needed.";
                    break;
                }

                messages.Add(new Message { Role = RoleType.User, Content = toolResults });
            }

            await WriteDone(httpResponse, text, state, notice, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // client disconnected — nothing to write
        }
        catch (Exception ex)
        {
            // Raw exception text can expose SQL / Anthropic internals — log it, send a generic message.
            logger.LogError(ex, "Chat stream failed for board {BoardId}", boardId);
            try
            {
                // If some actions already ran, the user must still see them, so finish with "done" rather than "error".
                if (state.Actions.Count > 0)
                    await WriteDone(httpResponse, text, state, ServiceUnavailableMessage, ct);
                else
                    await WriteSse(httpResponse, "error", new { message = ServiceUnavailableMessage }, ct);
            }
            catch { /* response may already be closed */ }
        }
    }

    private async Task RecordUsageAsync(StreamUsage usage, long promptChars)
    {
        if (usage.UsedEstimate)
            logger.LogWarning("Claude stream reported no token usage; recording an estimate for the AI budget");
        try
        {
            await budget.RecordAsync(usage.InputTokens(promptChars), usage.OutputTokens, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to record AI token usage");
        }
    }

    private static Task WriteDone(HttpResponse response, StringBuilder text, ChatTurnState state, string? notice, CancellationToken ct)
        => WriteSse(response, "done", new ChatDoneDto(
            text.ToString(),
            state.ProposedTasks.Count > 0 ? state.ProposedTasks : null,
            state.ProposedDeletions.Count > 0 ? state.ProposedDeletions : null,
            state.Actions,
            notice), ct);

    private static async Task WriteSse(HttpResponse response, string eventName, object data, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(data, CamelCase);
        await response.WriteAsync($"event: {eventName}\ndata: {json}\n\n", ct);
        await response.Body.FlushAsync(ct);
    }
}
