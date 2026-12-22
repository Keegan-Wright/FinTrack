using System.Buffers.Text;
using System.Text.Json;
using FinanceTracker.Contracts.Api;

namespace FinanceTracker.Contracts.Rules;

/// <summary>
/// A drafted rule carried in the rule editor's address, so it opens filled in without anything being saved, e.g. a
/// rule an AI drafted from what the user asked for. The editor only fills its form from it, the user saves it.
/// </summary>
public static class RuleDraftLink
{
    /// <summary>
    /// The query parameter the draft goes in.
    /// </summary>
    public const string Parameter = "draft";

    /// <summary>
    /// The longest draft read, so a mistyped or made up address can't fill the form with something enormous.
    /// </summary>
    public const int MostCharacters = 8_000;

    /// <summary>
    /// <paramref name="rule"/> as the parameter's value, JSON in URL safe base64.
    /// </summary>
    /// <param name="rule">The rule.</param>
    public static string Write(SaveRule rule) =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(rule, ApiJsonContext.Default.SaveRule));

    /// <summary>
    /// The rule in <paramref name="value"/>, null when there's none or it isn't one.
    /// </summary>
    /// <param name="value">The parameter's value.</param>
    public static SaveRule? Read(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MostCharacters)
        {
            return null;
        }

        try
        {
            byte[] json = Base64Url.DecodeFromChars(value);
            SaveRule? rule = JsonSerializer.Deserialize(json, ApiJsonContext.Default.SaveRule);

            return IsWhole(rule) ? rule : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether <paramref name="rule"/> has its lists and every item in them, which JSON can leave out as null.
    /// </summary>
    /// <param name="rule">The rule read.</param>
    private static bool IsWhole(SaveRule? rule)
    {
        if (rule?.Name is null || rule.Conditions is null || rule.Actions is null)
        {
            return false;
        }

        bool conditionsWhole = rule.Conditions.TrueForAll(static x => x is { Value: not null });
        bool actionsWhole = rule.Actions.TrueForAll(static x => x is not null);

        return conditionsWhole && actionsWhole;
    }
}
