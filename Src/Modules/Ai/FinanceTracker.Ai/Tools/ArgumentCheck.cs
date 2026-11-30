using System.Text.Json;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// Checks what a tool was given against what it takes. Anything else would be ignored, and the result wouldn't be what
/// was asked for.
/// </summary>
internal static class ArgumentCheck
{
    /// <summary>
    /// Why a call can't be answered, null when it can.
    /// </summary>
    /// <param name="tool">The tool's name.</param>
    /// <param name="schema">What it takes.</param>
    /// <param name="arguments">What it was given.</param>
    public static ToolRefusal? Refuse(string tool, JsonElement schema,
        IEnumerable<KeyValuePair<string, object?>> arguments)
    {
        List<string> known = [];
        if (schema.TryGetProperty("properties", out JsonElement properties))
        {
            known = properties.EnumerateObject().Select(static x => x.Name).ToList();
        }

        List<string> unknown = arguments
            .Where(x => !known.Contains(x.Key) && IsGiven(x.Value))
            .Select(static x => x.Key)
            .ToList();
        if (unknown.Count == 0)
        {
            return null;
        }

        string takes = known.Count == 0 ? "nothing" : string.Join(", ", known);
        return new ToolRefusal($"{tool} doesn't take {string.Join(" or ", unknown)}, so nothing was looked up. It " +
                               $"takes {takes}. Call it again with those only, or use another tool.", null, null)
        {
            UnknownArguments = unknown
        };
    }

    /// <summary>
    /// Whether an argument has a value, rather than being sent empty.
    /// </summary>
    /// <param name="value">The value.</param>
    private static bool IsGiven(object? value) => value switch
    {
        null => false,
        string text => text.Length > 0,
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => false,
        JsonElement { ValueKind: JsonValueKind.String } json => json.GetString()!.Length > 0,
        _ => true
    };
}
