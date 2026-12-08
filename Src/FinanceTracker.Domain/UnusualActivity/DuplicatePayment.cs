using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.UnusualActivity;

/// <summary>
/// Two payments that look like the same one charged twice, see <see cref="UnusualActivityChecker.Duplicates"/>.
/// </summary>
/// <param name="First">The earlier payment.</param>
/// <param name="Second">The later one, the possible duplicate.</param>
public sealed record DuplicatePayment(BankTransaction First, BankTransaction Second);
