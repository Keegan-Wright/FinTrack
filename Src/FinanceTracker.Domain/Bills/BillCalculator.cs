using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.Bills;

/// <summary>
/// Works out how bills stand from the transactions that paid them, nothing about a period is stored.
/// </summary>
public static class BillCalculator
{
    /// <summary>
    /// Days past its due date before an unpaid period is late, for weekends, bank holidays and slow banks.
    /// </summary>
    public const int LateAfterDays = 3;

    /// <summary>
    /// Each period of <paramref name="bill"/> due from <paramref name="from"/> to <paramref name="to"/>, both included.
    /// </summary>
    /// <param name="bill">The bill to work out.</param>
    /// <param name="transactions">The user's transactions, at least those paying the bill around those dates. Each
    /// counts for the due date nearest it, see <see cref="Bill.NearestDue"/>.</param>
    /// <param name="from">The first due date to include.</param>
    /// <param name="to">The last due date to include.</param>
    /// <param name="timeZone">Where the user is, so a payment falls on the day it was where they are.</param>
    /// <param name="today">Today where the user is, for when a period is late.</param>
    public static IReadOnlyList<BillPeriod> Periods(Bill bill, IEnumerable<BankTransaction> transactions,
        DateOnly from, DateOnly to, TimeZoneInfo timeZone, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(bill);
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(timeZone);

        Dictionary<DateOnly, List<BankTransaction>> byDue = transactions
            .Where(x => x.PaysBill(bill.Id))
            .GroupBy(x => bill.NearestDue(x.OccurredAt.LocalDayIn(timeZone)))
            .ToDictionary(static x => x.Key, static x => x.ToList());

        List<BillPeriod> periods = [];

        foreach (DateOnly due in bill.DueDatesBetween(from, to))
        {
            List<BankTransaction> payments = byDue.GetValueOrDefault(due, []);
            periods.Add(Period(bill, due, payments, timeZone, today));
        }

        return periods;
    }

    /// <summary>
    /// What <paramref name="bill"/> costs a month at the amount expected on <paramref name="on"/>, e.g. a weekly £10
    /// is £43.33, for the committed spending total. Nothing once it has ended by then.
    /// </summary>
    /// <param name="bill">The bill to work out.</param>
    /// <param name="on">The day to price it on.</param>
    public static decimal MonthlyCost(Bill bill, DateOnly on)
    {
        ArgumentNullException.ThrowIfNull(bill);

        if (bill.EndedOn < on)
        {
            return 0;
        }

        return Math.Round(bill.ExpectedOn(on) * PerMonth(bill.Frequency), 2);
    }

    /// <summary>
    /// What <paramref name="bill"/> costs a year at the amount expected on <paramref name="on"/>, e.g. a monthly
    /// £10.99 is £131.88. Nothing once it has ended by then.
    /// </summary>
    /// <param name="bill">The bill to work out.</param>
    /// <param name="on">The day to price it on.</param>
    public static decimal YearlyCost(Bill bill, DateOnly on)
    {
        ArgumentNullException.ThrowIfNull(bill);

        if (bill.EndedOn < on)
        {
            return 0;
        }

        return Math.Round(bill.ExpectedOn(on) * TimesAYear(bill.Frequency), 2);
    }

    /// <summary>
    /// How many times a year it's due, e.g. 13 for four-weekly.
    /// </summary>
    /// <param name="frequency">How often it's due.</param>
    public static int TimesAYear(BillFrequency frequency) => frequency switch
    {
        BillFrequency.Weekly => 52,
        BillFrequency.Fortnightly => 26,
        BillFrequency.FourWeekly => 13,
        BillFrequency.Quarterly => 4,
        BillFrequency.Yearly => 1,
        _ => 12
    };

    /// <summary>
    /// How the period due on <paramref name="due"/> stands, from the payments that paid it.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="due">The period's due date.</param>
    /// <param name="payments">The payments for the period.</param>
    /// <param name="timeZone">Where the user is, so a payment falls on the day it was where they are.</param>
    /// <param name="today">Today where the user is, for when a period is late.</param>
    private static BillPeriod Period(Bill bill, DateOnly due, List<BankTransaction> payments, TimeZoneInfo timeZone,
        DateOnly today)
    {
        decimal expected = bill.ExpectedOn(due);

        if (payments.Count == 0)
        {
            BillState unpaid = BillState.Upcoming;
            if (today.DayNumber - due.DayNumber > LateAfterDays)
            {
                unpaid = BillState.Late;
            }

            return new BillPeriod(due, expected, unpaid, 0, null, []);
        }

        // Money out less refunds, so a payment refunded in full leaves nothing paid
        decimal paid = Math.Max(0, -payments.Sum(static x => x.Amount));
        DateOnly paidOn = payments.Max(x => x.OccurredAt.LocalDayIn(timeZone));

        BillState state = BillState.Changed;
        if (bill.IsExpected(paid, due))
        {
            state = BillState.Paid;
        }

        return new BillPeriod(due, expected, state, paid, paidOn, payments.Select(static x => x.Id).ToList());
    }

    /// <summary>
    /// How many times a month it's due on average, e.g. 13 a year for four-weekly is 13/12.
    /// </summary>
    /// <param name="frequency">How often it's due.</param>
    private static decimal PerMonth(BillFrequency frequency) => frequency switch
    {
        BillFrequency.Weekly => 52m / 12,
        BillFrequency.Fortnightly => 26m / 12,
        BillFrequency.FourWeekly => 13m / 12,
        BillFrequency.Quarterly => 1m / 3,
        BillFrequency.Yearly => 1m / 12,
        _ => 1
    };
}
