using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// Money expected in or out of an account on a forecast day.
/// </summary>
public class ForecastDayItem
{
    /// <summary>
    /// What it is, e.g. a bill's name.
    /// </summary>
    [Description("What the money is, e.g. a bill's name")]
    public required string Name { get; init; }

    /// <summary>
    /// Money in as a positive amount, money out as a negative one.
    /// </summary>
    [Description("Money in as a positive amount, money out as a negative one")]
    public decimal Amount { get; init; }

    /// <summary>
    /// Where it comes from.
    /// </summary>
    [Description("Where the money comes from")]
    public ForecastItemKind Kind { get; init; }

    /// <summary>
    /// The account it's in or out of.
    /// </summary>
    [Description("The account the money is in or out of")]
    public Guid AccountId { get; init; }

    /// <summary>
    /// The user's own account money out goes into, null when it leaves their accounts.
    /// </summary>
    [Description("The user's own account the money goes into, null when it leaves their accounts")]
    public Guid? MovedToAccountId { get; init; }

    /// <summary>
    /// The bill, standing order or direct debit it comes from, so a what if can cancel it. Null for anything else.
    /// </summary>
    [Description("The bill, standing order or direct debit it comes from, empty for anything else")]
    public Guid? SourceId { get; init; }
}
