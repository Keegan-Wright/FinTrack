using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.MoneyOwed;

/// <summary>
/// Money in found to bring back money the user expected, see <see cref="MoneyBackMatcher"/>.
/// </summary>
/// <param name="Expected">What was expected.</param>
/// <param name="MoneyIn">The money in that brought it back.</param>
public sealed record MoneyBack(ExpectedMoney Expected, ITransactionFacts MoneyIn);
