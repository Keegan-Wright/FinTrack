namespace FinanceTracker.Contracts.MoneyOwed;

/// <summary>
/// The user saying money they expected has come back.
/// </summary>
public class TickOffMoneyBack
{
    /// <summary>
    /// The money in that brought it back, null when it came another way, e.g. in cash.
    /// </summary>
    public Guid? TransactionId { get; set; }
}
