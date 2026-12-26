using FinanceTracker.Domain.Debts;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// A projection's months in order, and the debts paid off on the way. Prices, saving, debts and withdrawals go the
/// same way however assets grow. Debts are paid at their fixed amounts, in the money of each month.
/// </summary>
internal sealed class ProjectionTimeline
{
    private readonly ProjectionInputs _inputs;
    private readonly bool _addFreedPayments;
    private readonly decimal[] _owed;
    private readonly List<ProjectionMonth> _months = [];
    private readonly List<ProjectedPayoff> _payoffs = [];
    private double _paidIntoAssets;
    private double _saved;
    private double _freedPayments;
    private double _paidPastTheEnd;
    private double _withdrawn;
    private decimal _freed;
    private decimal _leftOver;

    /// <param name="inputs">What it starts from today.</param>
    /// <param name="assumptions">How it expects things to go.</param>
    /// <param name="thisMonth">The first day of this month.</param>
    /// <param name="bornIn">The first day of the month the user was born.</param>
    /// <param name="months">How many months it runs.</param>
    public ProjectionTimeline(ProjectionInputs inputs, ProjectionAssumptions assumptions, DateOnly thisMonth,
        DateOnly bornIn, int months)
    {
        _inputs = inputs;
        _addFreedPayments = assumptions.AddFreedPayments;
        _owed = inputs.Debts.Select(static x => x.Owed).ToArray();

        ILookup<int, ProjectionWithdrawal> withdrawals = assumptions.Withdrawals
            .ToLookup(x => MonthsUntil(x.Age, thisMonth, bornIn));

        double saving = (double)inputs.MonthlySaving;
        double added = (double)inputs.Assets.Sum(static x => x.AddedEachMonth);
        _months.Add(Month(prices: 1, intoAssets: 1, intoCash: 0, []));

        for (int month = 1; month <= months; month++)
        {
            double prices = Math.Pow(1 + (double)assumptions.Inflation / 100, month / 12d);
            double intoAssets = assumptions.AddedRises ? prices : 1;
            decimal freed = _freed;
            _leftOver = 0;

            PayDebts(thisMonth.AddMonths(month));

            _months.Add(Month(prices, intoAssets, saving * prices + (double)(freed + _leftOver),
                [.. withdrawals[month]]));

            _saved += saving;
            _paidIntoAssets += added * intoAssets / prices;
            _freedPayments += (double)freed / prices;
            _paidPastTheEnd += (double)_leftOver / prices;
            _withdrawn += withdrawals[month].Where(static x => !x.IsKeptAsCash).Sum(static x => (double)x.Amount);
        }
    }

    /// <summary>
    /// Today, then each month to the end.
    /// </summary>
    public IReadOnlyList<ProjectionMonth> Months => _months;

    /// <summary>
    /// The debts paid off on the way, soonest first.
    /// </summary>
    public IReadOnlyList<ProjectedPayoff> Payoffs => _payoffs;

    /// <summary>
    /// What takes net worth from <paramref name="today"/> to <paramref name="end"/>.
    /// </summary>
    /// <param name="today">Net worth today.</param>
    /// <param name="end">Net worth at the end, at the chosen growth.</param>
    public ProjectionBreakdown Breakdown(decimal today, decimal end)
    {
        ProjectionMonth last = _months[^1];

        // What a last payment had over goes with the debt, as it's there even when freed payments aren't saved
        double paidOff = _months[0].Owed - last.Owed / last.Prices + _paidPastTheEnd;

        return new ProjectionBreakdown(today, ToMoney(_paidIntoAssets), ToMoney(_saved), ToMoney(paidOff),
            ToMoney(_freedPayments), ToMoney(_withdrawn), end);
    }

    /// <summary>
    /// How many months until the user reaches <paramref name="age"/>, 0 or less once they have.
    /// </summary>
    /// <param name="age">The age.</param>
    /// <param name="thisMonth">The first day of this month.</param>
    /// <param name="bornIn">The first day of the month they were born.</param>
    public static int MonthsUntil(int age, DateOnly thisMonth, DateOnly bornIn) =>
        (bornIn.Year + age - thisMonth.Year) * 12 + bornIn.Month - thisMonth.Month;

    /// <summary>
    /// The month with what's owed now.
    /// </summary>
    /// <param name="prices">How many times today's prices the month's are.</param>
    /// <param name="intoAssets">How many times today's amounts what's added to assets is.</param>
    /// <param name="intoCash">What goes into cash.</param>
    /// <param name="withdrawals">What's taken out.</param>
    private ProjectionMonth Month(double prices, double intoAssets, double intoCash,
        IReadOnlyList<ProjectionWithdrawal> withdrawals)
    {
        decimal owedOnHome = 0;

        for (int i = 0; i < _owed.Length; i++)
        {
            if (_inputs.Debts[i].IsOnHome)
            {
                owedOnHome += _owed[i];
            }
        }

        return new ProjectionMonth(prices, intoAssets, intoCash, (double)_owed.Sum(), (double)owedOnHome,
            withdrawals);
    }

    /// <summary>
    /// An amount to the penny.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static decimal ToMoney(double amount) => Math.Round((decimal)amount, 2);

    /// <summary>
    /// A month's payment off each debt, interest added on what's left. One without a payment stays level.
    /// </summary>
    /// <param name="month">The month.</param>
    private void PayDebts(DateOnly month)
    {
        for (int i = 0; i < _owed.Length; i++)
        {
            ProjectedDebt debt = _inputs.Debts[i];

            if (_owed[i] <= 0 || debt.StaysLevel)
            {
                continue;
            }

            _owed[i] -= debt.MonthlyPayment;

            if (_owed[i] > 0)
            {
                _owed[i] += DebtCalculator.MonthlyInterest(_owed[i], debt.InterestRate);

                continue;
            }

            // What's paid past the end stays in hand, and the payment is free from next month
            _leftOver -= _owed[i];
            _owed[i] = 0;
            _payoffs.Add(new ProjectedPayoff(debt.Name, month));

            if (_addFreedPayments)
            {
                _freed += debt.MonthlyPayment;
            }
        }
    }
}
