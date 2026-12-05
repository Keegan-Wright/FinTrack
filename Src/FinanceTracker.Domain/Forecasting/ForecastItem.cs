namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// Money expected in or out of an account on a day.
/// </summary>
/// <param name="On">The day it lands.</param>
/// <param name="AccountId">The account it's in or out of.</param>
/// <param name="Amount">Money in as a positive amount, money out as a negative one.</param>
/// <param name="Name">What it is, e.g. a bill's name.</param>
/// <param name="Kind">Where it comes from.</param>
/// <param name="MovedTo">The user's own account money out goes into, e.g. a card being paid. Null when it leaves
/// their accounts.</param>
/// <param name="SourceId">The bill, standing order or direct debit it comes from, so a what if can take it out. Null
/// for anything else.</param>
public sealed record ForecastItem(
    DateOnly On,
    Guid AccountId,
    decimal Amount,
    string Name,
    ForecastItemKind Kind,
    Guid? MovedTo = null,
    Guid? SourceId = null);
