namespace FinanceTracker.Infrastructure.Health;

/// <summary>
/// What a month's transactions add up to, for its health figures.
/// </summary>
internal sealed class HealthMonthSums
{
    /// <summary>
    /// Money in, transfers left out.
    /// </summary>
    public decimal MoneyIn { get; set; }

    /// <summary>
    /// Money out, transfers left out, as a positive amount.
    /// </summary>
    public decimal Spent { get; set; }

    /// <summary>
    /// The need group's amounts added up, negative is money out.
    /// </summary>
    public decimal Needs { get; set; }

    /// <summary>
    /// Money moved into savings less money taken back out.
    /// </summary>
    public decimal Saved { get; set; }

    /// <summary>
    /// Spending on bills.
    /// </summary>
    public decimal Fixed { get; set; }

    /// <summary>
    /// Paid towards debts.
    /// </summary>
    public decimal DebtPaid { get; set; }

    /// <summary>
    /// Whether any transaction fell in the month.
    /// </summary>
    public bool HasTransactions { get; set; }

    /// <summary>
    /// The need group's money out less its money back, never below 0.
    /// </summary>
    public decimal NeedsSpent => Math.Max(0m, -Needs);
}
