using FlowBoardAPI.Models;

namespace FlowBoardAPI.Features.Tasks;

/// <summary>
/// Strict priority parsing: accepts only the enum names (case-insensitive).
/// Enum.TryParse alone also accepts numeric strings such as "7", which would store an undefined priority.
/// </summary>
public static class PriorityParser
{
    public static readonly string[] Names = Enum.GetNames<Priority>();

    public static bool TryParse(string? value, out Priority priority)
    {
        priority = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var name = Names.FirstOrDefault(n => string.Equals(n, value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is not null && Enum.TryParse(name, out priority);
    }

    public static string AllowedValuesText => string.Join(", ", Names);
}
