using System.Globalization;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Reviews;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// Works out what a user saves a month for their net worth projection. Money in less money out over the last 12 full
/// months, transfers left out as they stay within net worth. Payments into an asset are added back, as the money is
/// still theirs. Debt payments stay out, as the projection's debts falling counts them.
/// </summary>
internal static class ProjectionSaving
{
    /// <summary>
    /// How many full months it looks back.
    /// </summary>
    public const int Months = 12;

    /// <summary>
    /// The average a month over the last <see cref="Months"/> full months the user has transactions in.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="thisMonth">The first day of this month, which isn't counted.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<WorkedOutSaving> WorkOutAsync(FinanceTrackerContext context, AccountsInView view,
        DateOnly thisMonth, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        DateOnly from = thisMonth.AddMonths(-Months);
        DateTime fromUtc = ReviewPeriods.StartOfDayUtc(from, timeZone);
        DateTime toUtc = ReviewPeriods.StartOfDayUtc(thisMonth, timeZone);

        // Dates are encrypted, so the day index narrows the read and the exact months are kept after decryption
        List<TransactionFacts> read = await TransactionFacts
            .Read(context.BankTransactions.InView(view)
                .WhereEncryptedDayBetween(x => x.OccurredAt, fromUtc, toUtc, context))
            .ToListAsync(cancellationToken);

        List<TransactionFacts> counted = read
            .Where(static x => x.CountsAsIncomeOrSpending)
            .Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
            .Where(x => x.OccurredAt.LocalDayIn(timeZone) >= from && x.OccurredAt.LocalDayIn(timeZone) < thisMonth)
            .ToList();

        if (counted.Count == 0)
        {
            return WorkedOutSaving.None;
        }

        HashSet<Guid> intoAssets = await IntoAssetsAsync(context, view, cancellationToken);

        decimal total = counted
            .Where(x => !intoAssets.Contains(x.Id))
            .Sum(static x => x.Amount);

        DateOnly first = counted.Min(x => x.OccurredAt.LocalDayIn(timeZone));
        int months = MonthsFrom(new DateOnly(first.Year, first.Month, 1), thisMonth);

        return new WorkedOutSaving(Math.Round(total / months, 2), months);
    }

    /// <summary>
    /// The transactions in view paying into or taken out of an asset's value, not its running costs.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<HashSet<Guid>> IntoAssetsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken)
    {
        // Its kind is encrypted, so it's kept to value links after reading
        List<KeyValuePair<Guid, AssetLinkKind>> linked = await context.BankTransactions.InView(view)
            .Where(static x => x.AssetPayment != null && x.AssetPayment.AssetId != null)
            .Select(static x => new KeyValuePair<Guid, AssetLinkKind>(x.Id, x.AssetPayment!.Kind))
            .ToListAsync(cancellationToken);

        return linked
            .Where(static x => x.Value == AssetLinkKind.Value)
            .Select(static x => x.Key)
            .ToHashSet();
    }

    /// <summary>
    /// The whole months from <paramref name="firstMonth"/> up to <paramref name="thisMonth"/>, at least 1.
    /// </summary>
    /// <param name="firstMonth">The first day of the first month.</param>
    /// <param name="thisMonth">The first day of this month.</param>
    private static int MonthsFrom(DateOnly firstMonth, DateOnly thisMonth)
    {
        int months = (thisMonth.Year - firstMonth.Year) * 12 + thisMonth.Month - firstMonth.Month;

        return Math.Clamp(months, 1, Months);
    }
}
