using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Domain.MoneyOwed;

/// <summary>
/// Finds the money in that brings back what the user expected. Money in on any account, on or after the day of the
/// payment, within <see cref="AmountPercent"/> of the amount expected. A move between the user's own accounts isn't
/// money back. Each money in brings back one, and one already used isn't used again.
/// </summary>
/// <remarks>
/// The oldest payments are matched first. Among money in that could bring one back, one whose description has who it's
/// from in comes first, then the closest in amount, then the earliest.
/// </remarks>
public static class MoneyBackMatcher
{
    /// <summary>
    /// How far money in can be from the amount expected, as a percentage of it, e.g. a refund less a small fee.
    /// </summary>
    public const decimal AmountPercent = 3;

    /// <summary>
    /// The money in that brings back each of <paramref name="expected"/> still to come.
    /// </summary>
    /// <param name="expected">What the user expects back. Those already back are skipped.</param>
    /// <param name="moneyIn">Transactions to look among.</param>
    /// <param name="used">Money in that already brought something back.</param>
    /// <param name="timeZone">Where the user is, so money falls on the day it was where they are.</param>
    public static IReadOnlyList<MoneyBack> Match(IEnumerable<ExpectedMoney> expected,
        IEnumerable<ITransactionFacts> moneyIn, IReadOnlySet<Guid> used, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(moneyIn);
        ArgumentNullException.ThrowIfNull(used);

        List<ITransactionFacts> open = moneyIn.Where(x => IsMoneyBack(x) && !used.Contains(x.Id)).ToList();
        HashSet<Guid> taken = [];
        List<MoneyBack> found = [];

        foreach (ExpectedMoney waiting in expected.Where(static x => !x.IsBack).OrderBy(static x => x.PaidOn))
        {
            ITransactionFacts? best = open
                .Where(x => !taken.Contains(x.Id) && x.OccurredAt.LocalDayIn(timeZone) >= waiting.PaidOn &&
                            IsCloseTo(x.Amount, waiting.Amount))
                .OrderByDescending(x => NamesWhoFrom(x, waiting.From))
                .ThenBy(x => Math.Abs(x.Amount - waiting.Amount))
                .ThenBy(static x => x.OccurredAt)
                .FirstOrDefault();

            if (best is null)
            {
                continue;
            }

            taken.Add(best.Id);
            found.Add(new MoneyBack(waiting, best));
        }

        return found;
    }

    /// <summary>
    /// The money in the user could say brought back <paramref name="expected"/>, any amount, on or after the day of the
    /// payment and not already used. Ordered as <see cref="Match"/> picks, those naming who it's from first, then the
    /// closest in amount, then the earliest.
    /// </summary>
    /// <param name="expected">What the user expects back.</param>
    /// <param name="moneyIn">Transactions to look among.</param>
    /// <param name="used">Money in that already brought something back.</param>
    /// <param name="timeZone">Where the user is, so money falls on the day it was where they are.</param>
    public static IReadOnlyList<ITransactionFacts> ChoicesFor(ExpectedMoney expected,
        IEnumerable<ITransactionFacts> moneyIn, IReadOnlySet<Guid> used, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(moneyIn);
        ArgumentNullException.ThrowIfNull(used);

        return moneyIn
            .Where(x => IsMoneyBack(x) && !used.Contains(x.Id) &&
                        x.OccurredAt.LocalDayIn(timeZone) >= expected.PaidOn)
            .OrderByDescending(x => NamesWhoFrom(x, expected.From))
            .ThenBy(x => Math.Abs(x.Amount - expected.Amount))
            .ThenBy(static x => x.OccurredAt)
            .ToList();
    }

    /// <summary>
    /// Whether it's money in that isn't moved from another of the user's own accounts.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static bool IsMoneyBack(ITransactionFacts transaction)
    {
        if (transaction.Amount <= 0)
        {
            return false;
        }

        return transaction.Transfer is not { Decision: TransferDecision.Transfer, PartnerHouseholdMemberId: null };
    }

    /// <summary>
    /// Whether <paramref name="amount"/> is within <see cref="AmountPercent"/> of <paramref name="expected"/>.
    /// </summary>
    private static bool IsCloseTo(decimal amount, decimal expected) =>
        Math.Abs(amount - expected) * 100 <= expected * AmountPercent;

    /// <summary>
    /// Whether the money in's description has who it's from in, ignoring case.
    /// </summary>
    private static bool NamesWhoFrom(ITransactionFacts transaction, string? from) =>
        from is not null && transaction.Description.Contains(from, StringComparison.OrdinalIgnoreCase);
}
