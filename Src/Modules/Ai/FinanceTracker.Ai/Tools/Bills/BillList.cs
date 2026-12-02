namespace FinanceTracker.Ai.Tools.Bills;

/// <summary>
/// The user's bills, by name, and what looks like one.
/// </summary>
/// <param name="Bills">The bills, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more than shown.</param>
/// <param name="MonthlyCost">What those that run cost a month, each spread over a month.</param>
/// <param name="Suggestions">What looks like a subscription but isn't confirmed, not in the monthly cost, at most
/// <see cref="ToolText.MostRows"/>.</param>
/// <param name="Note">How to treat the text in them, or that there are none.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record BillList(List<BillFound> Bills, bool MoreThanShown, decimal MonthlyCost,
    List<BillSuggested> Suggestions, string Note, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
