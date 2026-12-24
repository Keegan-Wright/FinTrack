namespace FinanceTracker.Domain.Debts;

/// <summary>
/// Plans paying off several debts at once. Each debt keeps its monthly payment, and the extra, with each cleared
/// debt's payment as it frees up, goes to the next debt in the strategy's order. Months follow
/// <see cref="DebtCalculator.Forecast"/>, paid first, then a month's interest on what's left.
/// </summary>
public static class DebtPayoffPlanner
{
    /// <summary>
    /// The plan for <paramref name="debts"/> with <paramref name="extra"/> more a month, paid in
    /// <paramref name="strategy"/>'s order.
    /// </summary>
    /// <param name="debts">The debts to pay off.</param>
    /// <param name="extra">How much more than the debts' own payments goes towards them a month.</param>
    /// <param name="strategy">Which debt the extra goes to first.</param>
    /// <param name="today">The day the plan starts.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="extra"/> is negative.</exception>
    public static DebtPayoffPlan Plan(IEnumerable<DebtToPlan> debts, decimal extra, PayoffStrategy strategy,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(debts);
        ArgumentOutOfRangeException.ThrowIfNegative(extra);

        List<Balance> balances = InOrder(debts, strategy).Select(static x => new Balance(x)).ToList();
        decimal everyMonth = extra + balances.Sum(static x => x.Debt.MonthlyPayment);
        Guid? extraGoesTo = balances.Find(static x => !x.IsPaidOff)?.Debt.Id;

        for (int month = 1; month <= DebtCalculator.MaximumMonths; month++)
        {
            List<Balance> open = balances.Where(static x => !x.IsPaidOff).ToList();

            if (open.Count == 0)
            {
                break;
            }

            Pay(open, everyMonth, today, month);

            if (month == 1)
            {
                KeepFirstMonth(balances);
            }

            AddInterest(open);
        }

        return Summarise(balances, today) with { ExtraGoesTo = extraGoesTo };
    }

    /// <summary>
    /// The debts paid off as they are now, each with only its own payment and nothing moving on when one clears.
    /// </summary>
    /// <param name="debts">The debts.</param>
    /// <param name="today">The day the plan starts.</param>
    public static DebtPayoffPlan AsTheyAre(IEnumerable<DebtToPlan> debts, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(debts);

        List<PlannedDebt> planned = debts
            .Select(x => new PlannedDebt(x.Id, DebtCalculator.Forecast(x.Owed, x.InterestRate, x.MonthlyPayment,
                today)) { FirstMonth = Math.Clamp(x.MonthlyPayment, 0, Math.Max(x.Owed, 0)) })
            .OrderBy(static x => x.Forecast.Months ?? int.MaxValue)
            .ToList();

        return Total(planned, today);
    }

    /// <summary>
    /// The debts in the order the strategy pays extra towards them. Ties go to the other strategy's order.
    /// </summary>
    private static IEnumerable<DebtToPlan> InOrder(IEnumerable<DebtToPlan> debts, PayoffStrategy strategy)
    {
        if (strategy == PayoffStrategy.Avalanche)
        {
            return debts.OrderByDescending(static x => x.InterestRate).ThenBy(static x => x.Owed);
        }

        return debts.OrderBy(static x => x.Owed).ThenByDescending(static x => x.InterestRate);
    }

    /// <summary>
    /// A month's payments. Each open debt gets its own payment first, then what's over goes down the order.
    /// </summary>
    private static void Pay(List<Balance> open, decimal everyMonth, DateOnly today, int month)
    {
        decimal left = everyMonth;

        foreach (Balance balance in open)
        {
            left -= balance.Take(balance.Debt.MonthlyPayment);
        }

        foreach (Balance balance in open)
        {
            if (left <= 0)
            {
                break;
            }

            left -= balance.Take(left);
        }

        foreach (Balance balance in open.Where(static x => x.Owed <= 0))
        {
            balance.PaidOff(today.AddMonths(month), month);
        }
    }

    /// <summary>
    /// Keeps what each debt was paid in the first month, for the first payday's allocation.
    /// </summary>
    private static void KeepFirstMonth(List<Balance> balances)
    {
        foreach (Balance balance in balances)
        {
            balance.KeepFirstMonth();
        }
    }

    /// <summary>
    /// A month's interest on what's left of each debt still open.
    /// </summary>
    private static void AddInterest(List<Balance> open)
    {
        foreach (Balance balance in open.Where(static x => !x.IsPaidOff))
        {
            balance.AddInterest(DebtCalculator.MonthlyInterest(balance.Owed, balance.Debt.InterestRate));
        }
    }

    /// <summary>
    /// Each debt's forecast, in the order they're paid off.
    /// </summary>
    private static DebtPayoffPlan Summarise(List<Balance> balances, DateOnly today)
    {
        List<PlannedDebt> planned = balances
            .Select(x => new PlannedDebt(x.Debt.Id, x.ForecastFrom(today)) { FirstMonth = x.FirstMonth })
            .OrderBy(static x => x.Forecast.Months ?? int.MaxValue)
            .ToList();

        return Total(planned, today);
    }

    /// <summary>
    /// The plan as a whole, never debt free when one debt never clears.
    /// </summary>
    private static DebtPayoffPlan Total(List<PlannedDebt> planned, DateOnly today)
    {
        if (planned.Exists(static x => x.Forecast.IsNeverPaidOff))
        {
            return new DebtPayoffPlan(null, null, null, planned);
        }

        if (planned.Count == 0)
        {
            return new DebtPayoffPlan(today, 0, 0, planned);
        }

        int months = planned.Max(static x => x.Forecast.Months ?? 0);
        decimal interest = planned.Sum(static x => x.Forecast.Interest ?? 0);

        return new DebtPayoffPlan(today.AddMonths(months), months, interest, planned);
    }

    /// <summary>
    /// What's left of one debt as the months go by.
    /// </summary>
    /// <param name="debt">The debt.</param>
    private sealed class Balance(DebtToPlan debt)
    {
        private DateOnly? _paidOffOn;

        private int _months;

        private decimal _interest;

        private decimal _paid;

        /// <summary>
        /// The debt.
        /// </summary>
        public DebtToPlan Debt { get; } = debt;

        /// <summary>
        /// What's owed now.
        /// </summary>
        public decimal Owed { get; private set; } = debt.Owed;

        /// <summary>
        /// What was paid towards it in the first month.
        /// </summary>
        public decimal FirstMonth { get; private set; }

        /// <summary>
        /// Whether it's cleared, true from the start when nothing's owed.
        /// </summary>
        public bool IsPaidOff => _paidOffOn is not null || Debt.Owed <= 0;

        /// <summary>
        /// When it's paid off, today when nothing was owed, never when it isn't by the last month planned.
        /// </summary>
        /// <param name="today">The day the plan starts.</param>
        public DebtForecast ForecastFrom(DateOnly today)
        {
            if (Debt.Owed <= 0)
            {
                return new DebtForecast(today, 0, 0);
            }

            if (_paidOffOn is null)
            {
                return DebtForecast.Never;
            }

            return new DebtForecast(_paidOffOn, _months, _interest);
        }

        /// <summary>
        /// Pays up to <paramref name="amount"/> off, never more than what's owed.
        /// </summary>
        /// <param name="amount">The most to pay.</param>
        /// <returns>What was paid.</returns>
        public decimal Take(decimal amount)
        {
            decimal paid = Math.Clamp(amount, 0, Owed);
            Owed -= paid;
            _paid += paid;

            return paid;
        }

        /// <summary>
        /// Keeps what's been paid so far as the first month's payment.
        /// </summary>
        public void KeepFirstMonth() => FirstMonth = _paid;

        /// <summary>
        /// Adds a month's interest.
        /// </summary>
        /// <param name="interest">The month's interest.</param>
        public void AddInterest(decimal interest)
        {
            Owed += interest;
            _interest += interest;
        }

        /// <summary>
        /// Marks it cleared.
        /// </summary>
        /// <param name="on">The day it's cleared.</param>
        /// <param name="months">How many months it took.</param>
        public void PaidOff(DateOnly on, int months)
        {
            _paidOffOn = on;
            _months = months;
        }
    }
}
