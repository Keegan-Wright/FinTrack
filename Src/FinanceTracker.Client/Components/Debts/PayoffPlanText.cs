using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Debts;

namespace FinanceTracker.Client.Components.Debts;

/// <summary>
/// How a debt payoff plan reads on screen. Each way of paying, when it's debt free and what it saves.
/// </summary>
public static class PayoffPlanText
{
    /// <summary>
    /// e.g. <c>Highest rate first</c>.
    /// </summary>
    /// <param name="strategy">The strategy.</param>
    public static string Name(PayoffStrategy strategy)
    {
        if (strategy == PayoffStrategy.Snowball)
        {
            return "Smallest balance first";
        }

        return "Highest rate first";
    }

    /// <summary>
    /// What a strategy is good for, e.g. <c>Pays the least interest</c>.
    /// </summary>
    /// <param name="strategy">The strategy.</param>
    public static string Hint(PayoffStrategy strategy)
    {
        if (strategy == PayoffStrategy.Snowball)
        {
            return "Clears a debt soonest";
        }

        return "Pays the least interest";
    }

    /// <summary>
    /// e.g. <c>Debt free by Mar 2028</c>, or that it never is.
    /// </summary>
    /// <param name="outcome">One way of paying.</param>
    public static string DebtFree(DebtPayoffOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        if (outcome.DebtFreeOn is not { } debtFreeOn)
        {
            return "Never debt free at these payments";
        }

        if (outcome.Months == 0)
        {
            return "Nothing left to pay";
        }

        return $"Debt free by {DebtText.Month(debtFreeOn)}";
    }

    /// <summary>
    /// e.g. <c>18 months, £1,234.00 interest</c>, or why one debt is never paid off.
    /// </summary>
    /// <param name="outcome">One way of paying.</param>
    public static string Summary(DebtPayoffOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        if (outcome.Months is not { } months || outcome.Interest is not { } interest)
        {
            return "A payment doesn't cover its interest";
        }

        string monthsText = months == 1 ? "1 month" : $"{months} months";

        return $"{monthsText}, {CurrencyFormatter.Format(interest)} interest";
    }

    /// <summary>
    /// What the plan saves against paying each debt as it is now, e.g. <c>7 months sooner and £420.00 less interest
    /// than paying as you are</c>. Null when it saves nothing, or either is never debt free.
    /// </summary>
    /// <param name="chosen">The plan's way of paying.</param>
    /// <param name="asTheyAre">Each debt with only its own payment.</param>
    public static string? Against(DebtPayoffOutcome chosen, DebtPayoffOutcome asTheyAre)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(asTheyAre);

        if (chosen.Months is not { } months || chosen.Interest is not { } interest)
        {
            return null;
        }

        if (asTheyAre.Months is not { } monthsNow || asTheyAre.Interest is not { } interestNow)
        {
            return "Paying as you are, one debt is never paid off";
        }

        int sooner = monthsNow - months;
        decimal saved = interestNow - interest;
        List<string> parts = [];

        if (sooner > 0)
        {
            parts.Add(sooner == 1 ? "1 month sooner" : $"{sooner} months sooner");
        }

        if (saved > 0)
        {
            parts.Add($"{CurrencyFormatter.Format(saved)} less interest");
        }

        if (parts.Count == 0)
        {
            return null;
        }

        return $"{string.Join(" and ", parts)} than paying as you are";
    }

    /// <summary>
    /// That the plan keeps a mortgage's rate after its deal ends, e.g. <c>Its deal ends 1 Mar 2028, the plan keeps
    /// today's rate after</c>. Null when it has no deal end.
    /// </summary>
    /// <param name="item">One debt in the plan.</param>
    public static string? KeepsRate(DebtPayoffItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.DealEndsOn is not { } dealEnds)
        {
            return null;
        }

        return $"Its deal ends {DebtText.Day(dealEnds)}, the plan keeps today's rate after";
    }

    /// <summary>
    /// What goes to the first debt in the order, the extra or, without one, each cleared debt's payment.
    /// </summary>
    /// <param name="extra">The extra a month.</param>
    public static string GoesHereFirst(decimal extra)
    {
        if (extra > 0)
        {
            return "The extra goes here first";
        }

        return "Paid off debts' payments go here first";
    }

    /// <summary>
    /// e.g. <c>1 mortgage left out</c>.
    /// </summary>
    /// <param name="count">How many were left out.</param>
    public static string MortgagesLeftOut(int count) =>
        count == 1 ? "1 mortgage left out" : $"{count} mortgages left out";
}
