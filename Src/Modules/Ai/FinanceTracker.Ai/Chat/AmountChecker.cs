using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FinanceTracker.Ai.Contracts.Chat;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Looks for the amounts in an answer in the data the model was given. Done here rather than by the model, which can
/// be as wrong about where a figure came from as about the figure.
/// </summary>
internal static class AmountChecker
{
    /// <summary>
    /// How long finding the amounts may take, as a model writes the text.
    /// </summary>
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The amounts in an answer, each once, with the source it's in.
    /// </summary>
    /// <param name="answer">The answer.</param>
    /// <param name="contents">The tool calls and results behind it.</param>
    public static List<AiAmountCheck> Check(string answer, IEnumerable<AIContent> contents)
    {
        List<(decimal Amount, string Source)> given = Given(contents);
        List<AiAmountCheck> checks = [];

        foreach (string written in AmountsIn(answer))
        {
            if (!decimal.TryParse(written, NumberStyles.Currency, CultureInfo.CurrentCulture, out decimal amount))
            {
                continue;
            }

            bool isWhole = !written.Contains(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator,
                StringComparison.Ordinal);

            string? foundIn = given.Find(x => IsSame(x.Amount, Math.Abs(amount), isWhole)).Source;

            // Finding a zero says nothing, there's one wherever nothing matched
            if (amount != 0 || foundIn is null)
            {
                checks.Add(new AiAmountCheck(written, foundIn));
            }
        }

        return checks;
    }

    /// <summary>
    /// Whether an amount given is the one written, which may have been rounded to whole pounds.
    /// </summary>
    /// <param name="given">The amount given.</param>
    /// <param name="written">The amount written.</param>
    /// <param name="isWhole">Whether it was written without pence.</param>
    private static bool IsSame(decimal given, decimal written, bool isWhole)
    {
        int places = isWhole ? 0 : 2;

        return Math.Round(given, places, MidpointRounding.AwayFromZero) == written;
    }

    /// <summary>
    /// The amounts written in an answer, with a currency symbol or pence, each once.
    /// </summary>
    /// <param name="answer">The answer.</param>
    private static List<string> AmountsIn(string answer)
    {
        NumberFormatInfo format = CultureInfo.CurrentCulture.NumberFormat;
        string symbol = Regex.Escape(format.CurrencySymbol);
        string group = Regex.Escape(format.NumberGroupSeparator);
        string point = Regex.Escape(format.NumberDecimalSeparator);
        string whole = $@"\d{{1,3}}(?:{group}\d{{3}})+|\d+";

        // Not part of a longer number or a date, and not a percentage
        string pattern = $@"(?<![\d.,])(?:{symbol}\s?(?:{whole})(?:{point}\d{{2}})?|(?:{whole}){point}\d{{2}})" +
                         @"(?!\d|[.,]\d|\s?%)";

        try
        {
            return Regex.Matches(answer, pattern, RegexOptions.CultureInvariant, MatchTimeout)
                .Select(static x => x.Value)
                .Distinct()
                .ToList();
        }
        catch (RegexMatchTimeoutException)
        {
            return [];
        }
    }

    /// <summary>
    /// Every amount the model was given, without its sign, with the source it's in.
    /// </summary>
    /// <param name="contents">The tool calls and results.</param>
    private static List<(decimal Amount, string Source)> Given(IEnumerable<AIContent> contents)
    {
        Dictionary<string, string> calls = [];
        List<(decimal Amount, string Source)> given = [];

        foreach (AIContent content in contents)
        {
            if (content is FunctionCallContent call)
            {
                calls[call.CallId] = ToolLabel.For(call.Name);
            }
            else if (content is FunctionResultContent { Result: JsonElement json } result
                     && calls.TryGetValue(result.CallId, out string? source))
            {
                given.AddRange(AmountsIn(json).Select(x => (Math.Abs(x), source)));
            }
        }

        return given;
    }

    /// <summary>
    /// The amounts in a tool's result, at any depth. Counts and percentages aren't, so an amount doesn't match one by
    /// chance.
    /// </summary>
    /// <param name="json">The result.</param>
    private static IEnumerable<decimal> AmountsIn(JsonElement json)
    {
        if (json.ValueKind == JsonValueKind.Array)
        {
            return json.EnumerateArray().SelectMany(AmountsIn);
        }

        if (json.ValueKind == JsonValueKind.Object)
        {
            return json.EnumerateObject().SelectMany(static x => AmountsIn(x));
        }

        return [];
    }

    /// <summary>
    /// The amounts in one of a result's values.
    /// </summary>
    /// <param name="property">The value.</param>
    private static IEnumerable<decimal> AmountsIn(JsonProperty property)
    {
        if (property.Value.ValueKind != JsonValueKind.Number)
        {
            return AmountsIn(property.Value);
        }

        if (ToolNumbers.IsAmount(property.Name))
        {
            return [property.Value.GetDecimal()];
        }

        return [];
    }
}
