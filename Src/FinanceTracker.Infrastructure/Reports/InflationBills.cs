using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Infrastructure.Bills;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// The bills in the inflation report. A steady bill goes by its price at the end of each period, one that varies with
/// use by its average payment in each. The headline is what they cost a year, so a big bill counts for more.
/// </summary>
/// <param name="Headline">What the bills paid in both periods cost a year, null when there are none.</param>
/// <param name="Compared">The bills paid in both, the biggest change over a year first.</param>
/// <param name="New">The bills first paid since the earlier period.</param>
/// <param name="Ended">The bills paid before that have stopped.</param>
internal sealed record InflationBills(
    InflationFigure? Headline,
    List<InflationBill> Compared,
    List<InflationOtherBill> New,
    List<InflationOtherBill> Ended)
{
    /// <param name="histories">The bills and all that was paid on them.</param>
    /// <param name="periods">The periods.</param>
    public static InflationBills Build(IEnumerable<BillPaymentHistory> histories, InflationPeriods periods)
    {
        List<(InflationBill Bill, int TimesAYear)> compared = [];
        List<InflationOtherBill> started = [];
        List<InflationOtherBill> ended = [];

        foreach (BillPaymentHistory history in histories)
        {
            DateOnly first = history.Payments[0].On;
            DateOnly last = history.Payments[^1].On;

            if (HasEnded(history.Bill, last, periods.To))
            {
                if (last >= periods.EarlierFrom)
                {
                    ended.Add(Other(history));
                }

                continue;
            }

            if (first > periods.EarlierTo)
            {
                started.Add(Other(history));
                continue;
            }

            compared.Add((Compare(history, periods), BillCalculator.TimesAYear(history.Bill.Frequency)));
        }

        InflationFigure? headline = null;

        if (compared.Count > 0)
        {
            headline = new InflationFigure
            {
                Before = compared.Sum(static x => x.Bill.Before * x.TimesAYear),
                Now = compared.Sum(static x => x.Bill.Now * x.TimesAYear)
            };
        }

        List<InflationBill> ordered = compared
            .OrderByDescending(static x => Math.Abs(x.Bill.Change * x.TimesAYear))
            .ThenBy(static x => x.Bill.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(static x => x.Bill)
            .ToList();

        return new InflationBills(headline, ordered, ByName(started), ByName(ended));
    }

    /// <summary>
    /// What a bill cost in each period.
    /// </summary>
    /// <param name="history">The bill, first paid by the end of the earlier period.</param>
    /// <param name="periods">The periods.</param>
    private static InflationBill Compare(BillPaymentHistory history, InflationPeriods periods)
    {
        decimal tolerance = history.Bill.TolerancePercent;

        List<(DateOnly On, decimal Paid)> recent = history.Payments
            .Where(x => x.On >= periods.EarlierFrom)
            .ToList();

        bool varies = BillPriceHistory.VariesWithUse(recent, tolerance);

        // First paid by the end of the earlier period, so there's always a price
        decimal before = BillPriceHistory.PriceOn(history.Payments, periods.EarlierTo, tolerance)!.Value;
        decimal now = BillPriceHistory.PriceOn(history.Payments, periods.To, tolerance)!.Value;

        if (varies)
        {
            before = Average(recent, periods.EarlierFrom, periods.EarlierTo) ?? before;
            now = Average(recent, periods.From, periods.To) ?? now;
        }

        return new InflationBill
        {
            Name = history.Bill.Name,
            Frequency = BillMapper.ToContract(history.Bill.Frequency),
            VariesWithUse = varies,
            Before = before,
            Now = now
        };
    }

    /// <summary>
    /// The average payment from <paramref name="from"/> to <paramref name="to"/>, null without any.
    /// </summary>
    /// <param name="payments">The payments.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    private static decimal? Average(IEnumerable<(DateOnly On, decimal Paid)> payments, DateOnly from, DateOnly to)
    {
        List<decimal> paid = payments
            .Where(x => x.On >= from && x.On <= to)
            .Select(static x => x.Paid)
            .ToList();

        if (paid.Count == 0)
        {
            return null;
        }

        return Math.Round(paid.Average(), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Whether the bill had stopped by <paramref name="day"/>. The bank says when a standing order or direct debit
    /// has. A subscription or one added by hand may never be ended, so two missed payments say so. One may only be
    /// late, or not synced yet.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="lastPaid">The day it was last paid.</param>
    /// <param name="day">The last day looked at.</param>
    private static bool HasEnded(Bill bill, DateOnly lastPaid, DateOnly day)
    {
        if (bill.EndedOn <= day)
        {
            return true;
        }

        if (bill.SourceId is not null)
        {
            return false;
        }

        if (bill.NextDue(bill.NearestDue(lastPaid).AddDays(1)) is not { } missed)
        {
            return false;
        }

        DateOnly? missedAgain = bill.NextDue(missed.AddDays(1));

        return missedAgain?.AddDays(BillMatcher.WindowDays) < day;
    }

    /// <summary>
    /// A bill only paid in one period.
    /// </summary>
    /// <param name="history">The bill.</param>
    private static InflationOtherBill Other(BillPaymentHistory history) => new()
    {
        Name = history.Bill.Name,
        Frequency = BillMapper.ToContract(history.Bill.Frequency),
        Amount = history.Payments[^1].Paid
    };

    /// <summary>
    /// The bills in order of name.
    /// </summary>
    /// <param name="bills">The bills.</param>
    private static List<InflationOtherBill> ByName(List<InflationOtherBill> bills) =>
        bills.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
}
