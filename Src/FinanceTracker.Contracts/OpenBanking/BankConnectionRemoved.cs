namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// What happened when a bank connection was removed.
/// </summary>
public sealed record BankConnectionRemoved
{
    /// <summary>
    /// The services that couldn't be told to stop reading the bank, so the user has to end it there themselves.
    /// Empty when every one was told.
    /// </summary>
    public IReadOnlyList<OpenBankingAggregator> NotStopped { get; init; } = [];
}
