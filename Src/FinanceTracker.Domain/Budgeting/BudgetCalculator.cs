using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Domain.Budgeting;

/// <summary>
/// Works out how budgets are doing from the user's transactions, nothing about spending is stored. A
/// <see cref="BudgetMonth"/> is the user's period named after that month, from pay to pay or a calendar month, see
/// <see cref="PayCalendar"/>, so past months are worked out the same way as the current one.
/// A one-off budget is worked out over its own days instead.
/// </summary>
public static class BudgetCalculator
{
    /// <summary>
    /// How <paramref name="budget"/> is doing in <paramref name="month"/>, rolling over from its first month.
    /// </summary>
    /// <param name="budget">The budget to work out.</param>
    /// <param name="transactions">The user's transactions, at least those from the budget's first month on.</param>
    /// <param name="month">The month to work out.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls in the month it was where they are.</param>
    /// <param name="today">Today where the user is, for the pace.</param>
    /// <param name="calendar">The user's periods, which month each transaction counts in.</param>
    /// <param name="shownCopies">The hidden copies of merged joint accounts in the transactions, by hidden copy, each
    /// with its shown copy. A hidden copy's transactions there fill gaps in the shown one, so count as its. None when
    /// there are none.</param>
    /// <param name="moves">Money moved to and from the budget, see <see cref="BudgetMove"/>. Each month's is added to
    /// or taken from what it has, and rolls over with the rest. None when there are none.</param>
    /// <param name="keepOut">What one-off budgets keep out of monthly ones, see <see cref="OneOffBudgetKeepOut"/>. None
    /// when not given.</param>
    /// <param name="spentBefore">What was spent in earlier months, by month, as <see cref="SpentByMonth"/> works it
    /// out. Those months' transactions needn't be given. None when not given.</param>
    /// <returns>Null before the budget's first month.</returns>
    /// <exception cref="ArgumentException">It's a one-off budget, see <see cref="ForOneOff"/>.</exception>
    public static BudgetMonthResult? ForMonth(Budget budget, IEnumerable<BankTransaction> transactions,
        BudgetMonth month, TimeZoneInfo timeZone, DateOnly today, PayCalendar calendar,
        IReadOnlyDictionary<Guid, Guid>? shownCopies = null, IEnumerable<BudgetMove>? moves = null,
        OneOffBudgetKeepOut? keepOut = null, IReadOnlyDictionary<BudgetMonth, decimal>? spentBefore = null)
    {
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(timeZone);
        ArgumentNullException.ThrowIfNull(calendar);

        if (budget.IsOneOff)
        {
            throw new ArgumentException("A one-off budget has no months, see ForOneOff.", nameof(budget));
        }

        if (month < budget.FirstMonth)
        {
            return null;
        }

        IReadOnlyDictionary<Guid, Guid> shownAs = shownCopies ?? new Dictionary<Guid, Guid>();
        Func<BankTransaction, decimal> amountOf = AmountOf(budget, shownAs, keepOut, timeZone);

        Dictionary<BudgetMonth, List<BankTransaction>> byMonth =
            CoveredByMonth(budget, transactions, month, shownAs, timeZone, calendar);

        Dictionary<BudgetMonth, decimal> movedByMonth = (moves ?? [])
            .GroupBy(static x => x.Month)
            .ToDictionary(static x => x.Key, x => x.Sum(move => move.ChangeTo(budget.Id)));

        decimal carriedIn = 0;

        for (BudgetMonth current = budget.FirstMonth; current < month; current = current.Next)
        {
            decimal remaining = budget.LimitFor(current)!.Value + carriedIn + movedByMonth.GetValueOrDefault(current) -
                                SpentEarlier(current, spentBefore, amountOf, byMonth);

            carriedIn = CarryOver(budget.RolloverMode, remaining);
        }

        decimal limit = budget.LimitFor(month)!.Value;
        decimal moved = movedByMonth.GetValueOrDefault(month);
        List<BankTransaction> inMonth = byMonth.GetValueOrDefault(month, []);

        PayPeriod period = calendar.Named(month.Year, month.Month);
        int daysIn = DaysIn(period, today);

        return new BudgetMonthResult(month, limit, carriedIn, Spent(amountOf, byMonth, month),
            -inMonth.Where(static x => x.IsPending).Sum(amountOf),
            Math.Round((limit + carriedIn + moved) * daysIn / period.Days, 2), daysIn, period.Days)
        {
            Moved = moved
        };
    }

    /// <summary>
    /// What <paramref name="budget"/> spent in each month from its first to <paramref name="through"/>, as
    /// <see cref="ForMonth"/> counts it, so a later month can be worked out without those months' transactions.
    /// Every month is there, nothing for one with no spending.
    /// </summary>
    /// <param name="budget">A monthly budget.</param>
    /// <param name="transactions">The user's transactions, at least those from the budget's first month to
    /// <paramref name="through"/>.</param>
    /// <param name="through">The last month to work out.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls in the month it was where they are.</param>
    /// <param name="calendar">The user's periods, which month each transaction counts in.</param>
    /// <param name="shownCopies">The hidden copies of merged joint accounts, see <see cref="ForMonth"/>. None when
    /// there are none.</param>
    /// <param name="keepOut">What one-off budgets keep out of monthly ones, see <see cref="OneOffBudgetKeepOut"/>. None
    /// when not given.</param>
    /// <exception cref="ArgumentException">It's a one-off budget, which has no months.</exception>
    public static Dictionary<BudgetMonth, decimal> SpentByMonth(Budget budget,
        IEnumerable<BankTransaction> transactions, BudgetMonth through, TimeZoneInfo timeZone, PayCalendar calendar,
        IReadOnlyDictionary<Guid, Guid>? shownCopies = null, OneOffBudgetKeepOut? keepOut = null)
    {
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(timeZone);
        ArgumentNullException.ThrowIfNull(calendar);

        if (budget.IsOneOff)
        {
            throw new ArgumentException("A one-off budget has no months.", nameof(budget));
        }

        IReadOnlyDictionary<Guid, Guid> shownAs = shownCopies ?? new Dictionary<Guid, Guid>();
        Func<BankTransaction, decimal> amountOf = AmountOf(budget, shownAs, keepOut, timeZone);

        Dictionary<BudgetMonth, List<BankTransaction>> byMonth =
            CoveredByMonth(budget, transactions, through, shownAs, timeZone, calendar);

        Dictionary<BudgetMonth, decimal> spent = [];

        for (BudgetMonth current = budget.FirstMonth; current <= through; current = current.Next)
        {
            spent[current] = Spent(amountOf, byMonth, current);
        }

        return spent;
    }

    /// <summary>
    /// How <paramref name="budget"/> is doing on <paramref name="today"/>.
    /// </summary>
    /// <param name="budget">A one-off budget.</param>
    /// <param name="transactions">The user's transactions, at least those from the day it counts from to its
    /// last.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls on the day it was where they are.</param>
    /// <param name="today">Today where the user is, for the pace.</param>
    /// <param name="shownCopies">The hidden copies of merged joint accounts in the transactions, by hidden copy, each
    /// with its shown copy, see <see cref="ForMonth"/>. None when there are none.</param>
    /// <exception cref="ArgumentException">It's a monthly budget, see <see cref="ForMonth"/>.</exception>
    public static OneOffBudgetResult ForOneOff(Budget budget, IEnumerable<BankTransaction> transactions,
        TimeZoneInfo timeZone, DateOnly today, IReadOnlyDictionary<Guid, Guid>? shownCopies = null)
    {
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(timeZone);

        if (!budget.IsOneOff)
        {
            throw new ArgumentException("A monthly budget is worked out by month, see ForMonth.", nameof(budget));
        }

        OneOffBudgetDetails oneOff = budget.OneOff;
        IReadOnlyDictionary<Guid, Guid> shownAs = shownCopies ?? new Dictionary<Guid, Guid>();

        decimal all = 0;
        decimal before = 0;
        decimal pending = 0;

        foreach (BankTransaction transaction in transactions)
        {
            DateOnly day = transaction.OccurredAt.LocalDayIn(timeZone);

            if (!oneOff.Counts(day))
            {
                continue;
            }

            decimal amount = budget.AmountOf(transaction, CountsOn(transaction, shownAs));
            all += amount;

            if (day < oneOff.StartsOn)
            {
                before += amount;
            }

            if (transaction.IsPending)
            {
                pending += amount;
            }
        }

        int daysIn = Math.Clamp(today.DayNumber - oneOff.StartsOn.DayNumber + 1, 0, oneOff.Days);

        return new OneOffBudgetResult(oneOff.Total, Math.Max(0, -all), Math.Max(0, -before), -pending, daysIn,
            oneOff.Days);
    }

    /// <summary>
    /// Money out in <paramref name="month"/> that none of <paramref name="budgets"/> cover, so nothing goes unseen,
    /// less refunds. A transaction is covered when a budget covers its account and has no tags, otherwise by the tags
    /// of the budgets that cover its account, only the parts carrying them when it's split. A one-off budget covers
    /// it only on a day it counts. Untagged money in could be income or a refund, so only what the bank calls a
    /// purchase counts, see <see cref="BankTransaction.IsRefund"/>. Never below nothing.
    /// </summary>
    /// <param name="budgets">The user's budgets, monthly and one-off.</param>
    /// <param name="transactions">The user's transactions, at least those in the month.</param>
    /// <param name="month">The month to work out.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls in the month it was where they are.</param>
    /// <param name="calendar">The user's periods, which month each transaction counts in.</param>
    public static decimal Unbudgeted(IEnumerable<Budget> budgets, IEnumerable<BankTransaction> transactions,
        BudgetMonth month, TimeZoneInfo timeZone, PayCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(budgets);
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(timeZone);
        ArgumentNullException.ThrowIfNull(calendar);

        List<Budget> covering = budgets
            .Where(static x => !x.CoversNothing)
            .Where(x => x.IsOneOff || month >= x.FirstMonth)
            .ToList();

        decimal net = 0;

        foreach (BankTransaction transaction in transactions)
        {
            if (!transaction.CountsAsIncomeOrSpending || (transaction.Amount >= 0 && !transaction.IsRefund))
            {
                continue;
            }

            DateOnly day = transaction.OccurredAt.LocalDayIn(timeZone);

            if (MonthOf(day, calendar) != month)
            {
                continue;
            }

            net += transaction.Amount - Budgeted(covering, transaction, day);
        }

        return Math.Max(0, -net);
    }

    /// <summary>
    /// How much of <paramref name="transaction"/> any of <paramref name="budgets"/> cover. All of it when one covers
    /// its account without tags, otherwise what's under the tags of those covering its account. A one-off budget
    /// only covers it on a day it counts.
    /// </summary>
    /// <param name="budgets">The monthly budgets running in its month, and the one-off budgets.</param>
    /// <param name="transaction">The transaction to check.</param>
    /// <param name="day">The day it was, where the user is.</param>
    private static decimal Budgeted(List<Budget> budgets, BankTransaction transaction, DateOnly day)
    {
        List<Budget> onItsAccount = budgets
            .Where(x => !x.IsOneOff || x.CountsOn(day))
            .Where(x => x.AccountIds.Count == 0 || x.AccountIds.Contains(transaction.AccountId))
            .ToList();

        if (onItsAccount.Exists(static x => x.TagIds.Count == 0))
        {
            return transaction.Amount;
        }

        HashSet<Guid> tags = onItsAccount.SelectMany(static x => x.TagIds).ToHashSet();

        return transaction.AmountUnder(tags);
    }

    /// <summary>
    /// How much of a transaction counts towards <paramref name="budget"/>, once one-off budgets have kept out theirs.
    /// </summary>
    /// <param name="budget">A monthly budget.</param>
    /// <param name="shownCopies">Each hidden copy's shown copy, by hidden copy.</param>
    /// <param name="keepOut">What one-off budgets keep out, none when null.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static Func<BankTransaction, decimal> AmountOf(Budget budget, IReadOnlyDictionary<Guid, Guid> shownCopies,
        OneOffBudgetKeepOut? keepOut, TimeZoneInfo timeZone)
    {
        OneOffBudgetKeepOut keptOut = keepOut ?? OneOffBudgetKeepOut.None;

        return x => keptOut.AmountFor(budget, x, CountsOn(x, shownCopies), x.OccurredAt.LocalDayIn(timeZone));
    }

    /// <summary>
    /// The transactions <paramref name="budget"/> covers, by the month they count in, from its first month to
    /// <paramref name="through"/>.
    /// </summary>
    /// <param name="budget">A monthly budget.</param>
    /// <param name="transactions">The user's transactions.</param>
    /// <param name="through">The last month wanted.</param>
    /// <param name="shownCopies">Each hidden copy's shown copy, by hidden copy.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="calendar">The user's periods.</param>
    private static Dictionary<BudgetMonth, List<BankTransaction>> CoveredByMonth(Budget budget,
        IEnumerable<BankTransaction> transactions, BudgetMonth through, IReadOnlyDictionary<Guid, Guid> shownCopies,
        TimeZoneInfo timeZone, PayCalendar calendar) =>
        transactions
            .Where(x => budget.Covers(x, CountsOn(x, shownCopies)))
            .GroupBy(x => MonthOf(x.OccurredAt.LocalDayIn(timeZone), calendar))
            .Where(x => x.Key >= budget.FirstMonth && x.Key <= through)
            .ToDictionary(static x => x.Key, static x => x.ToList());

    /// <summary>
    /// What was spent in an earlier <paramref name="month"/>, from <paramref name="spentBefore"/> when it's known
    /// there, otherwise from its transactions.
    /// </summary>
    /// <param name="month">The earlier month.</param>
    /// <param name="spentBefore">What's known of earlier months, by month, none when null.</param>
    /// <param name="amountOf">How much of a transaction counts towards the budget.</param>
    /// <param name="byMonth">The transactions given, by the month they count in.</param>
    private static decimal SpentEarlier(BudgetMonth month, IReadOnlyDictionary<BudgetMonth, decimal>? spentBefore,
        Func<BankTransaction, decimal> amountOf, Dictionary<BudgetMonth, List<BankTransaction>> byMonth)
    {
        if (spentBefore is not null && spentBefore.TryGetValue(month, out decimal spent))
        {
            return spent;
        }

        return Spent(amountOf, byMonth, month);
    }

    /// <summary>
    /// Money out less refunds, so a purchase refunded in full leaves the budget as it was. What counts of each
    /// transaction is <see cref="Budget.AmountOf(BankTransaction, Guid)"/>. Never below nothing. Money in can cancel
    /// spending but not add to what the budget allows, e.g. income that happens to carry the tag.
    /// </summary>
    /// <param name="amountOf">How much of a transaction counts towards the budget.</param>
    /// <param name="byMonth">The user's transactions grouped by the month they count in.</param>
    /// <param name="month">The month to work out.</param>
    private static decimal Spent(Func<BankTransaction, decimal> amountOf,
        Dictionary<BudgetMonth, List<BankTransaction>> byMonth, BudgetMonth month) =>
        Math.Max(0, -byMonth.GetValueOrDefault(month, []).Sum(amountOf));

    /// <summary>
    /// The account <paramref name="transaction"/> counts as being on. The shown copy for a merged joint account's
    /// hidden copy, otherwise its own.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="shownCopies">Each hidden copy's shown copy, by hidden copy.</param>
    private static Guid CountsOn(BankTransaction transaction, IReadOnlyDictionary<Guid, Guid> shownCopies) =>
        shownCopies.GetValueOrDefault(transaction.AccountId, transaction.AccountId);

    /// <summary>
    /// What of a month's <paramref name="remaining"/> carries into the next.
    /// </summary>
    /// <param name="mode">The budget's rollover mode.</param>
    /// <param name="remaining">What was left, negative when overspent.</param>
    private static decimal CarryOver(RolloverMode mode, decimal remaining) => mode switch
    {
        RolloverMode.CarryUnderspend => Math.Max(remaining, 0),
        RolloverMode.CarryBoth => remaining,
        _ => 0
    };

    /// <summary>
    /// The month the period <paramref name="day"/> falls in is named after.
    /// </summary>
    /// <param name="day">The day to look at.</param>
    /// <param name="calendar">The user's periods.</param>
    public static BudgetMonth MonthOf(DateOnly day, PayCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);

        PayPeriod period = calendar.Containing(day);

        return new BudgetMonth(period.Year, period.Month);
    }

    /// <summary>
    /// How many of <paramref name="period"/>'s days have begun by <paramref name="today"/>, today included, all of them
    /// once it's over and none before it starts.
    /// </summary>
    /// <param name="period">The period.</param>
    /// <param name="today">Today where the user is.</param>
    private static int DaysIn(PayPeriod period, DateOnly today)
    {
        int daysIn = today.DayNumber - period.Start.DayNumber + 1;

        return Math.Clamp(daysIn, 0, period.Days);
    }
}
