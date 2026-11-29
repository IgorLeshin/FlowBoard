using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FlowBoardAPI.Features.Boards.Chat;

/// <summary>
/// Tolerant readers for tool input JSON. The model sometimes sends numbers as strings ("3") or strings as numbers;
/// JsonNode.GetValue&lt;T&gt; throws on such mismatches, which used to abort the whole turn after earlier tools had
/// already changed the board.
/// </summary>
public static class ToolInput
{
    /// <summary>True when the property is present with a non-null value.</summary>
    public static bool Has(JsonNode? input, string name) => input is JsonObject obj && obj[name] is not null;

    public static bool TryGetInt(JsonNode? input, string name, out int value)
    {
        value = 0;
        if (input is not JsonObject obj || obj[name] is not JsonValue node) return false;

        switch (node.GetValueKind())
        {
            case JsonValueKind.Number:
                if (node.TryGetValue(out int i)) { value = i; return true; }
                if (node.TryGetValue(out double d) && d == Math.Floor(d) && d is >= int.MinValue and <= int.MaxValue)
                {
                    value = (int)d;
                    return true;
                }
                return false;
            case JsonValueKind.String:
                return int.TryParse(node.GetValue<string>().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
            default:
                return false;
        }
    }

    /// <summary>The property as a string (numbers and booleans are converted), or null when missing, null or not a scalar.</summary>
    public static string? GetString(JsonNode? input, string name)
    {
        if (input is not JsonObject obj || obj[name] is not JsonValue node) return null;
        return node.GetValueKind() switch
        {
            JsonValueKind.String => node.GetValue<string>(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => node.ToJsonString(),
            _ => null
        };
    }

    public static JsonArray? GetArray(JsonNode? input, string name)
        => input is JsonObject obj ? obj[name] as JsonArray : null;
}
