namespace FinanceTracker.Domain.YearlyCosts;

/// <summary>
/// Where a <see cref="YearlyCost"/> comes from.
/// </summary>
public enum YearlyCostSource
{
    /// <summary>
    /// A bill paid quarterly or yearly.
    /// </summary>
    Bill = 1,

    /// <summary>
    /// A yearly calendar event with an amount to save for it, e.g. one added by hand for a cost paid by card.
    /// </summary>
    Event = 2
}
