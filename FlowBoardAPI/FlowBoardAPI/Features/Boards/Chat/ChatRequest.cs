using System.ComponentModel.DataAnnotations;

namespace FlowBoardAPI.Features.Boards.Chat;

/// <summary>One earlier chat message replayed to the model. Role is "user" or "assistant".</summary>
public record ChatHistoryMessage(string Role, string Text);

/// <summary>
/// Body of POST /api/boards/{id}/chat/stream. [ApiController] rejects requests that fail these checks with 400
/// before any Anthropic call is made.
/// History is sent by the client, so it is treated as untrusted and size-capped: it is re-sent to Claude on every
/// step of the tool loop, and without caps a client could make each request cost up to the model's context limit.
/// </summary>
public record ChatRequest(
    [Required, StringLength(ChatRequest.MaxMessageLength, MinimumLength = 1)] string Message,
    IReadOnlyList<ChatHistoryMessage>? History = null) : IValidatableObject
{
    public const int MaxMessageLength = 2000;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Repeats the parameter attributes so the rule holds for any validator: MVC applies attributes on record
        // constructor parameters, System.ComponentModel.DataAnnotations.Validator only reads property attributes.
        if (string.IsNullOrWhiteSpace(Message) || Message.Length > MaxMessageLength)
            yield return new ValidationResult($"Message is required and must be at most {MaxMessageLength} characters.", [nameof(Message)]);

        if (History is null || History.Count == 0) yield break;

        if (History.Count > AiLimits.MaxHistoryMessages)
        {
            yield return Error($"History may contain at most {AiLimits.MaxHistoryMessages} messages.");
            yield break;
        }

        // The Messages API needs strictly alternating roles starting with "user"; the new Message is the next user turn,
        // so the history must end with an assistant message.
        if (History.Count % 2 != 0)
            yield return Error("History must end with an assistant message.");

        var totalChars = 0;
        for (var i = 0; i < History.Count; i++)
        {
            var entry = History[i];
            if (entry is null)
            {
                yield return Error($"History[{i}] is missing.");
                continue;
            }

            var expectedRole = i % 2 == 0 ? "user" : "assistant";
            if (!string.Equals(entry.Role, expectedRole, StringComparison.Ordinal))
                yield return Error($"History[{i}].Role must be \"{expectedRole}\" (roles alternate, starting with \"user\").");

            if (string.IsNullOrWhiteSpace(entry.Text))
            {
                yield return Error($"History[{i}].Text is required.");
                continue;
            }

            var maxChars = expectedRole == "user" ? MaxMessageLength : AiLimits.MaxHistoryAssistantChars;
            if (entry.Text.Length > maxChars)
                yield return Error($"History[{i}].Text must be at most {maxChars} characters.");

            totalChars += entry.Text.Length;
        }

        if (totalChars > AiLimits.MaxHistoryTotalChars)
            yield return Error($"History may contain at most {AiLimits.MaxHistoryTotalChars} characters in total.");
    }

    private static ValidationResult Error(string message) => new(message, [nameof(History)]);
}
