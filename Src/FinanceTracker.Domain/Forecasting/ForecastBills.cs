using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// What a bill puts in a forecast.
/// </summary>
public static class ForecastBills
{
    /// <summary>
    /// Each of <paramref name="periods"/> still to be paid, for what's expected, on the day it's due. One due in the
    /// last few days and not paid yet lands today. One <see cref="BillState.Late"/> is left out, as it may have moved
    /// or stopped.
    /// </summary>
    /// <param name="name">The bill's name.</param>
    /// <param name="accountId">The account it's paid from, as the user sees it.</param>
    /// <param name="periods">Its periods, see <see cref="BillCalculator.Periods"/>.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="kind">Where it comes from.</param>
    /// <param name="movedTo">The user's own account its payments go into, null when they leave their accounts.</param>
    /// <param name="sourceId">The bill, standing order or direct debit it is, null when there's none to name.</param>
    public static IEnumerable<ForecastItem> Due(string name, Guid accountId, IEnumerable<BillPeriod> periods,
        DateOnly today, ForecastItemKind kind, Guid? movedTo, Guid? sourceId = null)
    {
        ArgumentNullException.ThrowIfNull(periods);

        foreach (BillPeriod period in periods)
        {
            if (period.PaymentIds.Count > 0 || period.State == BillState.Late || period.Expected <= 0)
            {
                continue;
            }

            DateOnly on = period.Due;

            if (on < today)
            {
                on = today;
            }

            yield return new ForecastItem(on, accountId, -period.Expected, name, kind, movedTo, sourceId);
        }
    }

    /// <summary>
    /// The account a bill's latest payment moved money to, when it was matched as a move between the user's own
    /// accounts, e.g. paying off their card. Null otherwise, or before it's been paid.
    /// </summary>
    /// <param name="payments">The bill's payments.</param>
    public static Guid? MovedTo(IEnumerable<BankTransaction> payments)
    {
        ArgumentNullException.ThrowIfNull(payments);

        BankTransaction? latest = payments.MaxBy(static x => x.OccurredAt);

        if (latest?.Transfer is { Decision: TransferDecision.Transfer, PartnerAccountId: { } partner })
        {
            return partner;
        }

        return null;
    }
}
