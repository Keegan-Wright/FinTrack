namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// What the user pays against the same dates a year earlier, from their own bills, places and tags.
/// </summary>
/// <param name="From">The first day looked at.</param>
/// <param name="To">The last day looked at.</param>
/// <param name="EarlierFrom">The first day of the same dates a year earlier, null without enough history.</param>
/// <param name="EarlierTo">The last day of the same dates a year earlier, null without enough history.</param>
/// <param name="Bills">What the bills paid in both periods cost a year, null for none.</param>
/// <param name="Places">What the visits made cost at the average a visit in each period, null for none.</param>
/// <param name="Tags">What was spent on the tags used in both periods, null for none.</param>
/// <param name="BillPrices">The bills paid in both periods, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="NewBills">The bills first paid since the earlier dates.</param>
/// <param name="EndedBills">The bills paid before that have stopped.</param>
/// <param name="PlacePrices">The places visited often enough in both, at most <see cref="ToolText.MostRows"/>.
/// </param>
/// <param name="TagSpending">The tags spent on in both, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether any list had more than shown.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record InflationSummary(DateOnly From, DateOnly To, DateOnly? EarlierFrom, DateOnly? EarlierTo,
    PriceChange? Bills, PriceChange? Places, PriceChange? Tags, List<BillPriceFound> BillPrices,
    List<OtherBillFound> NewBills, List<OtherBillFound> EndedBills, List<PlacePriceFound> PlacePrices,
    List<TagSpendingFound> TagSpending, bool MoreThanShown, string Link)
{
    /// <summary>
    /// How the figures are worked out, or why there are none.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// The accounts it's narrowed to, null for all.
    /// </summary>
    public List<string>? OnAccounts { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
