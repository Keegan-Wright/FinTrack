using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Domain.TaxYears;

/// <summary>
/// What a tax year's transactions add up to against its allowances. Totals only, no tax is worked out. Pending
/// transactions are left out, as their amounts can still change.
/// </summary>
public static class TaxYearAllowances
{
    /// <summary>
    /// What was paid into each ISA in <paramref name="year"/>, by account. Money in that isn't interest, as interest
    /// doesn't use the allowance, and isn't moved from another ISA, as a transfer between ISAs doesn't either.
    /// </summary>
    /// <param name="transactions">The transactions to look through.</param>
    /// <param name="isaAccountIds">The accounts that are ISAs.</param>
    /// <param name="accountOf">The account each transaction counts as on.</param>
    /// <param name="year">The tax year.</param>
    /// <param name="timeZone">Where the user is, for each transaction's day.</param>
    public static Dictionary<Guid, decimal> IsaPaidIn(IEnumerable<BankTransaction> transactions,
        IReadOnlySet<Guid> isaAccountIds, Func<BankTransaction, Guid> accountOf, TaxYear year,
        TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(isaAccountIds);
        ArgumentNullException.ThrowIfNull(accountOf);

        return transactions
            .Where(x => x.Amount > 0 && !x.IsPending && !x.IsInterest)
            .Where(x => isaAccountIds.Contains(accountOf(x)))
            .Where(x => !IsFromAnotherIsa(x, isaAccountIds))
            .Where(x => year.Contains(x.OccurredAt.LocalDayIn(timeZone)))
            .GroupBy(accountOf)
            .ToDictionary(static x => x.Key, static x => x.Sum(static t => t.Amount));
    }

    /// <summary>
    /// What was paid in <paramref name="year"/> into one ISA kept as an asset, e.g. a stocks and shares ISA the bank
    /// can't share. Money out of an account linked to it, unless that account is itself an ISA, as a transfer between
    /// ISAs doesn't use the allowance. Then the payday lines into it that were done, and what the user says they paid
    /// in from elsewhere.
    /// </summary>
    /// <param name="linked">The transactions linked to the asset.</param>
    /// <param name="isaAccountIds">The accounts that are ISAs.</param>
    /// <param name="paydayLines">The payday lines into the asset that were done.</param>
    /// <param name="paidElsewhere">What the user says they paid in from elsewhere in the year.</param>
    /// <param name="year">The tax year.</param>
    /// <param name="timeZone">Where the user is, for each transaction's day.</param>
    public static decimal IsaAssetPaidIn(IEnumerable<BankTransaction> linked, IReadOnlySet<Guid> isaAccountIds,
        IEnumerable<AllocationMonthLine> paydayLines, decimal paidElsewhere, TaxYear year, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(linked);
        ArgumentNullException.ThrowIfNull(isaAccountIds);
        ArgumentNullException.ThrowIfNull(paydayLines);

        decimal fromTransactions = linked
            .Where(x => x.Amount < 0 && !x.IsPending && !isaAccountIds.Contains(x.AccountId))
            .Where(x => year.Contains(x.OccurredAt.LocalDayIn(timeZone)))
            .Sum(static x => -x.Amount);

        decimal fromPayday = paydayLines
            .Where(x => x.DoneOn is { } done && year.Contains(done))
            .Sum(static x => x.Given);

        return fromTransactions + fromPayday + paidElsewhere;
    }

    /// <summary>
    /// The savings interest earned in <paramref name="year"/> that counts against the Personal Savings Allowance, by
    /// account. An ISA's interest is tax free so is left out, and a joint account's counts half, as it's shared
    /// equally for tax.
    /// </summary>
    /// <param name="transactions">The transactions to look through.</param>
    /// <param name="isaAccountIds">The accounts that are ISAs.</param>
    /// <param name="jointAccountIds">The accounts that are joint accounts.</param>
    /// <param name="accountOf">The account each transaction counts as on.</param>
    /// <param name="year">The tax year.</param>
    /// <param name="timeZone">Where the user is, for each transaction's day.</param>
    public static Dictionary<Guid, decimal> InterestEarned(IEnumerable<BankTransaction> transactions,
        IReadOnlySet<Guid> isaAccountIds, IReadOnlySet<Guid> jointAccountIds, Func<BankTransaction, Guid> accountOf,
        TaxYear year, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(isaAccountIds);
        ArgumentNullException.ThrowIfNull(jointAccountIds);
        ArgumentNullException.ThrowIfNull(accountOf);

        return transactions
            .Where(x => x.IsInterest && !x.IsPending)
            .Where(x => !isaAccountIds.Contains(accountOf(x)))
            .Where(x => year.Contains(x.OccurredAt.LocalDayIn(timeZone)))
            .GroupBy(accountOf)
            .ToDictionary(static x => x.Key,
                x => YourShare(x.Sum(static t => t.Amount), jointAccountIds.Contains(x.Key)));
    }

    /// <summary>
    /// Whether <paramref name="transaction"/> is money moved in from another of the ISAs.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="isaAccountIds">The accounts that are ISAs.</param>
    private static bool IsFromAnotherIsa(BankTransaction transaction, IReadOnlySet<Guid> isaAccountIds)
    {
        TransferInfo? transfer = transaction.Transfer;

        if (transfer is not { Decision: TransferDecision.Transfer, PartnerAccountId: { } partnerAccountId })
        {
            return false;
        }

        return isaAccountIds.Contains(partnerAccountId);
    }

    /// <summary>
    /// The user's share of interest earned, half on a joint account, rounded to the penny.
    /// </summary>
    /// <param name="amount">The interest earned.</param>
    /// <param name="isJoint">Whether it's on a joint account.</param>
    private static decimal YourShare(decimal amount, bool isJoint)
    {
        if (!isJoint)
        {
            return amount;
        }

        return Math.Round(amount / 2, 2, MidpointRounding.AwayFromZero);
    }
}
