namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// The bank's code for the kind of transaction.
/// </summary>
public sealed record EnableBankingBankTransactionCode
{
    /// <summary>
    /// What it means.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// The code.
    /// </summary>
    public string? Code { get; init; }

    /// <summary>
    /// The code within it.
    /// </summary>
    public string? SubCode { get; init; }
}
