using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Inflation;

/// <summary>
/// What the user pays against the same dates a year earlier. It's their own bills, places and tags, not a price index.
/// Bills, places and tags each have their own headline, never added together as the same spending can be in more than
/// one.
/// </summary>
public class InflationReport
{
    /// <summary>
    /// The first day looked at.
    /// </summary>
    [Description("The first day looked at")]
    public required DateOnly From { get; init; }

    /// <summary>
    /// The last day looked at.
    /// </summary>
    [Description("The last day looked at")]
    public required DateOnly To { get; init; }

    /// <summary>
    /// The first day of the same dates a year earlier, null when the transactions don't go back that far.
    /// </summary>
    [Description("The first day of the same dates a year earlier, empty when there isn't enough history")]
    public DateOnly? EarlierFrom { get; init; }

    /// <summary>
    /// The last day of the same dates a year earlier, null when the transactions don't go back that far.
    /// </summary>
    [Description("The last day of the same dates a year earlier, empty when there isn't enough history")]
    public DateOnly? EarlierTo { get; init; }

    /// <summary>
    /// The day of the first transaction, null without any.
    /// </summary>
    [Description("The day of the first transaction")]
    public DateOnly? HistoryFrom { get; init; }

    /// <summary>
    /// How many full months are compared when the user chose no dates, up to 12. Null when they did.
    /// </summary>
    [Description("How many full months are compared when no dates were chosen")]
    public int? MonthsCompared { get; init; }

    /// <summary>
    /// What the bills paid in both periods cost a year, null when there are none.
    /// </summary>
    [Description("What the bills paid in both periods cost a year")]
    public InflationFigure? Bills { get; init; }

    /// <summary>
    /// What the visits in the dates looked at cost, at the average a visit in each period. Going more often isn't a
    /// rise. Null when no place was visited often enough.
    /// </summary>
    [Description("What the visits made cost at the average a visit in each period")]
    public InflationFigure? Places { get; init; }

    /// <summary>
    /// What was spent on the tags used in both periods, each transaction once. Null when there are none.
    /// </summary>
    [Description("What was spent on the tags used in both periods, each transaction once")]
    public InflationFigure? Tags { get; init; }

    /// <summary>
    /// The bills paid in both periods, the biggest change over a year first.
    /// </summary>
    [Description("The bills paid in both periods")]
    public IList<InflationBill> BillPrices { get; init; } = [];

    /// <summary>
    /// The bills first paid since the earlier dates.
    /// </summary>
    [Description("The bills first paid since the earlier dates")]
    public IList<InflationOtherBill> NewBills { get; init; } = [];

    /// <summary>
    /// The bills paid before that have stopped.
    /// </summary>
    [Description("The bills paid before that have stopped")]
    public IList<InflationOtherBill> EndedBills { get; init; } = [];

    /// <summary>
    /// The places visited often enough in both periods, the most spent first.
    /// </summary>
    [Description("The places visited often enough in both periods")]
    public IList<InflationPlace> PlacePrices { get; init; } = [];

    /// <summary>
    /// The tags spent on in both periods, the most spent first.
    /// </summary>
    [Description("The tags spent on in both periods")]
    public IList<InflationTag> TagSpending { get; init; } = [];

    /// <summary>
    /// Whether there's a year of earlier history to compare with.
    /// </summary>
    [Description("Whether there's enough earlier history to compare with")]
    public bool CanCompare => EarlierFrom is not null;
}
