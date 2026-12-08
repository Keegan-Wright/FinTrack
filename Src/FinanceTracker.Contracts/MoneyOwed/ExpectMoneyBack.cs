namespace FinanceTracker.Contracts.MoneyOwed;

/// <summary>
/// Money the user expects back for a payment.
/// </summary>
public class ExpectMoneyBack
{
    /// <summary>
    /// The longest who it's from can be.
    /// </summary>
    public const int MaxFromLength = 100;

    /// <summary>
    /// The payment it's for, money out.
    /// </summary>
    public Guid TransactionId { get; set; }

    /// <summary>
    /// How much is expected back, more than 0.
    /// </summary>
    public decimal? Amount { get; set; }

    /// <summary>
    /// Who it's expected from, empty when not said.
    /// </summary>
    public string? From { get; set; }

    /// <summary>
    /// The day it should be back by.
    /// </summary>
    public DateOnly? DueOn { get; set; }
}
