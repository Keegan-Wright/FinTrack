namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// What an account a payday's money moves through is called.
/// </summary>
/// <param name="Name">The account.</param>
/// <param name="BankName">The bank it's with.</param>
internal sealed record PaydayAccountName(string Name, string BankName);
