namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// What removing a bank connection took with it, for what's done once it's saved.
/// </summary>
/// <param name="AccountCount">How many accounts went.</param>
/// <param name="TransactionCount">How many transactions went.</param>
/// <param name="DocumentIds">Its documents, whose files are deleted once the rows are gone.</param>
/// <param name="Partners">The other halves of its transfers, which stay and are matched again.</param>
internal sealed record RemovedBankData(int AccountCount, int TransactionCount, IReadOnlyList<Guid> DocumentIds,
    IReadOnlyList<Guid> Partners);
