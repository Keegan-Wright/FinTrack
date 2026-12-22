using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Puts what a tool was asked for in words, from the call itself rather than anything the model says about it.
/// </summary>
internal static class SourceDetails
{
    /// <summary>
    /// The tools that cover everything when they aren't given dates.
    /// </summary>
    private static readonly HashSet<string> PeriodTools =
        ["get_totals", "get_spending_breakdown", "search_transactions"];

    /// <summary>
    /// The tools that can be narrowed to accounts and banks.
    /// </summary>
    private static readonly HashSet<string> AccountTools =
    [
        "get_totals", "get_spending_breakdown", "compare_periods", "search_transactions", "get_balance_history",
        "get_regular_payments"
    ];

    /// <summary>
    /// The tools that can be narrowed to tags and text.
    /// </summary>
    private static readonly HashSet<string> FilterTools = ["get_totals", "compare_periods", "search_transactions"];

    /// <summary>
    /// What a call asked for, e.g. <c>Eating out, all dates</c>, null when nothing narrows it.
    /// </summary>
    /// <param name="call">The call.</param>
    public static string? For(FunctionCallContent call)
    {
        Dictionary<string, JsonElement> arguments = Arguments(call);
        List<string> parts = [];
        AddFilters(parts, call.Name, arguments);
        AddPeriods(parts, call.Name, arguments);

        if (parts.Count == 0)
        {
            return null;
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// A day as the app shows one, null for text that isn't a day.
    /// </summary>
    /// <param name="text">The text, a day as yyyy-MM-dd.</param>
    public static string? Day(string text)
    {
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateOnly day))
        {
            return day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
        }

        return null;
    }

    /// <summary>
    /// Adds what the call is narrowed to, leaving out anything the tool ignores.
    /// </summary>
    /// <param name="parts">Takes the parts.</param>
    /// <param name="tool">The tool.</param>
    /// <param name="arguments">What the call was given.</param>
    private static void AddFilters(List<string> parts, string tool, Dictionary<string, JsonElement> arguments)
    {
        if (tool == "get_spending_breakdown" && Text(arguments, "by") is { } by)
        {
            parts.Add($"by {by.ToLowerInvariant()}");
        }

        if (tool is "get_debts" or "get_savings_goals" && Text(arguments, "name") is { } name)
        {
            parts.Add(name);
        }

        if (FilterTools.Contains(tool))
        {
            parts.AddRange(Texts(arguments, "tags"));

            if (Text(arguments, "text") is { } text)
            {
                parts.Add($"\"{text}\"");
            }
        }

        if (AccountTools.Contains(tool))
        {
            parts.AddRange(Texts(arguments, "banks"));
            int count = Texts(arguments, "accountIds").Count;

            if (count > 0)
            {
                parts.Add(count == 1 ? "1 account" : $"{count} accounts");
            }
        }

        if (tool == "search_transactions")
        {
            AddAmounts(parts, arguments);
        }

        if (tool == "get_days")
        {
            parts.AddRange(Texts(arguments, "kinds").Select(static x => x.ToLowerInvariant()));
        }
    }

    /// <summary>
    /// Adds which way the money moved and how much.
    /// </summary>
    /// <param name="parts">Takes the parts.</param>
    /// <param name="arguments">What the call was given.</param>
    private static void AddAmounts(List<string> parts, Dictionary<string, JsonElement> arguments)
    {
        if (Text(arguments, "direction") is { } direction)
        {
            parts.Add($"money {direction.ToLowerInvariant()}");
        }

        if (Text(arguments, "minAmount") is { } least)
        {
            parts.Add($"{least} or more");
        }

        if (Text(arguments, "maxAmount") is { } most)
        {
            parts.Add($"{most} or less");
        }
    }

    /// <summary>
    /// Adds the dates the call covers.
    /// </summary>
    /// <param name="parts">Takes the parts.</param>
    /// <param name="tool">The tool.</param>
    /// <param name="arguments">What the call was given.</param>
    private static void AddPeriods(List<string> parts, string tool, Dictionary<string, JsonElement> arguments)
    {
        if (PeriodTools.Contains(tool))
        {
            parts.Add(Period(Text(arguments, "from"), Text(arguments, "to")));
        }
        else if (tool == "compare_periods")
        {
            string first = Period(Text(arguments, "firstFrom"), Text(arguments, "firstTo"));
            string second = Period(Text(arguments, "secondFrom"), Text(arguments, "secondTo"));
            parts.Add($"{first} against {second}");
        }
        else if (tool == "get_balance_history")
        {
            parts.Add(BalancePeriod(Text(arguments, "from"), Text(arguments, "to")));
        }
        else if (tool == "get_days" && Text(arguments, "from") is { } day)
        {
            parts.Add(Days(day, Text(arguments, "to")));
        }
        else if (tool == "get_bills" && Text(arguments, "month") is { } month && Text(arguments, "year") is { } year)
        {
            parts.Add($"month {month} of {year}");
        }
        else if (tool == "get_upcoming_payments" && Text(arguments, "days") is { } days)
        {
            parts.Add($"next {days} days");
        }
    }

    /// <summary>
    /// The dates from one day to another, either null for no limit.
    /// </summary>
    /// <param name="from">The first day as it was given.</param>
    /// <param name="to">The last day as it was given.</param>
    private static string Period(string? from, string? to)
    {
        if (from is null && to is null)
        {
            return "all dates";
        }

        if (from is null)
        {
            return $"everything up to {Day(to!) ?? to}";
        }

        if (to is null)
        {
            return $"from {Day(from) ?? from}";
        }

        return $"{Day(from) ?? from} to {Day(to) ?? to}";
    }

    /// <summary>
    /// The days from one to another, just the one when they're the same or there's no last.
    /// </summary>
    /// <param name="from">The first day as it was given.</param>
    /// <param name="to">The last day as it was given.</param>
    private static string Days(string from, string? to)
    {
        if (to is null || to == from)
        {
            return Day(from) ?? from;
        }

        return Period(from, to);
    }

    /// <summary>
    /// The dates balances cover, the last 12 months of them without a first day.
    /// </summary>
    /// <param name="from">The first day as it was given.</param>
    /// <param name="to">The last day as it was given.</param>
    private static string BalancePeriod(string? from, string? to)
    {
        if (from is not null)
        {
            return to is null ? Period(from, null) : Days(from, to);
        }

        return to is null ? "last 12 months" : $"12 months up to {Day(to) ?? to}";
    }

    /// <summary>
    /// What a call was given. Values come as JSON once saved, and as whatever the provider made of them before.
    /// </summary>
    /// <param name="call">The call.</param>
    private static Dictionary<string, JsonElement> Arguments(FunctionCallContent call)
    {
        Dictionary<string, JsonElement> arguments = [];

        foreach ((string name, object? value) in call.Arguments ?? new Dictionary<string, object?>())
        {
            arguments[name] = JsonSerializer.SerializeToElement(value, AIJsonUtilities.DefaultOptions);
        }

        return arguments;
    }

    /// <summary>
    /// An argument as text, null when it wasn't given.
    /// </summary>
    /// <param name="arguments">What the call was given.</param>
    /// <param name="name">The argument.</param>
    private static string? Text(Dictionary<string, JsonElement> arguments, string name)
    {
        if (!arguments.TryGetValue(name, out JsonElement value)
            || value.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))
        {
            return null;
        }

        string text = value.ToString();

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>
    /// The texts in an argument that's a list, none when it isn't one.
    /// </summary>
    /// <param name="arguments">What the call was given.</param>
    /// <param name="name">The argument.</param>
    private static List<string> Texts(Dictionary<string, JsonElement> arguments, string name)
    {
        if (!arguments.TryGetValue(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray().Select(static x => x.ToString()).ToList();
    }
}
