using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.OpenBanking.Balances;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// The user's own debts not linked to an account that Just me leaves out, as they belong to someone else in their
/// household. Each day's stored net worth has them taken off already, so what they owed that day is added back, worked
/// out the same way as when it was stored, see <see cref="DebtsOwed"/>. One linked to an account counts through that
/// account's balance.
/// </summary>
/// <param name="Owed">What they owed on any day.</param>
internal sealed record OwnDebtsLeftOut(DebtsOwed Owed)
{
    /// <summary>
    /// The debts left out, by id.
    /// </summary>
    public IReadOnlySet<Guid> Ids { get; } = Owed.Debts.Select(static x => x.Id).ToHashSet();

    /// <summary>
    /// Each day's net worth with what the debts left out owed that day given back.
    /// </summary>
    /// <param name="points">Each day's net worth, with every one of the user's own debts taken off.</param>
    public List<NetWorthPoint> GiveBack(List<NetWorthPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        if (Ids.Count == 0)
        {
            return points;
        }

        return points.ConvertAll(GiveBack);
    }

    /// <summary>
    /// The user's own debts in <paramref name="view"/> that Just me leaves out, none outside Just me.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<OwnDebtsLeftOut> LoadAsync(FinanceTrackerContext context, Guid userId,
        AccountsInView view, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(view);

        if (!view.IsJustMe)
        {
            return new OwnDebtsLeftOut(new DebtsOwed([], [], timeZone));
        }

        List<Debt> debts = (await context.Debts.OwnedBy(userId).AsNoTracking()
                .Where(static x => x.AccountId == null && x.BelongsToHouseholdMemberId != null)
                .ToListAsync(cancellationToken))
            .Where(x => !HouseholdBelonging.KeepsInJustMe(x, view.YouAsMembers, isOwn: true))
            .ToList();

        if (debts.Count == 0)
        {
            return new OwnDebtsLeftOut(new DebtsOwed([], [], timeZone));
        }

        List<BankTransaction> payments = await context.BankTransactions.OwnedBy(userId).AsNoTracking()
            .Where(static x => x.DebtPayment != null && x.DebtPayment.DebtId != null)
            .ToListAsync(cancellationToken);

        return new OwnDebtsLeftOut(new DebtsOwed(debts, payments, timeZone));
    }

    /// <summary>
    /// One day's net worth with what the debts left out owed that day given back.
    /// </summary>
    /// <param name="point">The day's net worth.</param>
    private NetWorthPoint GiveBack(NetWorthPoint point)
    {
        decimal owed = Owed.On(point.Date);

        return new NetWorthPoint
        {
            Date = point.Date,
            Assets = point.Assets,
            Liabilities = point.Liabilities - owed,
            NetWorth = point.NetWorth + owed,
            IsDerived = point.IsDerived,
            IsStale = point.IsStale
        };
    }
}
