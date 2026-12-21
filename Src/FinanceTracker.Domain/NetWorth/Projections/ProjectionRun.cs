using FinanceTracker.Domain.Debts;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// One run of a projection, month by month, at one growth. Works in the money of each month, so debts are paid at
/// their fixed amounts, and gives its figures in today's money.
/// </summary>
internal sealed class ProjectionRun
{
    private readonly ProjectionInputs _inputs;
    private readonly bool _addFreedPayments;
    private readonly decimal _inflationFactor;
    private readonly decimal _cashFactor;
    private readonly decimal[] _assetFactors;
    private readonly decimal[] _assetValues;
    private readonly decimal[] _owed;
    private readonly List<ProjectedPayoff> _payoffs = [];
    private decimal _cash;
    private decimal _freed;
    private decimal _prices = 1;

    /// <param name="inputs">What it starts from.</param>
    /// <param name="assumptions">How it expects things to go.</param>
    /// <param name="shift">Points added to every growth rate, 0 for the chosen growth.</param>
    public ProjectionRun(ProjectionInputs inputs, ProjectionAssumptions assumptions, decimal shift)
    {
        _inputs = inputs;
        _addFreedPayments = assumptions.AddFreedPayments;
        _inflationFactor = MonthlyFactor(assumptions.Inflation);
        decimal cashRate = assumptions.GrowthRates.Cash ?? assumptions.Inflation;
        _cashFactor = MonthlyFactor(cashRate + shift);

        _assetFactors = inputs.Assets
            .Select(x => MonthlyFactor((assumptions.GrowthRates.For(x.Kind) ?? assumptions.Inflation) + shift))
            .ToArray();

        _assetValues = inputs.Assets.Select(static x => x.Value).ToArray();
        _owed = inputs.Debts.Select(static x => x.Owed).ToArray();
        _cash = inputs.Cash;
    }

    /// <summary>
    /// The debts paid off so far, soonest first.
    /// </summary>
    public IReadOnlyList<ProjectedPayoff> Payoffs => _payoffs;

    /// <summary>
    /// Net worth now, in today's money.
    /// </summary>
    public decimal NetWorth => Math.Round((_cash + _assetValues.Sum() - _owed.Sum()) / _prices, 2);

    /// <summary>
    /// Net worth now in today's money, the home and the mortgages on it left out.
    /// </summary>
    public decimal WithoutHome
    {
        get
        {
            decimal homes = 0;

            for (int i = 0; i < _assetValues.Length; i++)
            {
                if (_inputs.Assets[i].IsHome)
                {
                    homes += _assetValues[i];
                }
            }

            decimal mortgages = 0;

            for (int i = 0; i < _owed.Length; i++)
            {
                if (_inputs.Debts[i].IsOnHome)
                {
                    mortgages += _owed[i];
                }
            }

            return Math.Round((_cash + _assetValues.Sum() - homes - (_owed.Sum() - mortgages)) / _prices, 2);
        }
    }

    /// <summary>
    /// Moves on a month. Prices rise, cash and assets grow and are added to, then debts are paid.
    /// </summary>
    /// <param name="month">The first day of the month it moves to.</param>
    public void Step(DateOnly month)
    {
        _prices *= _inflationFactor;
        _cash = _cash * _cashFactor + _inputs.MonthlySaving * _prices + _freed;

        for (int i = 0; i < _assetValues.Length; i++)
        {
            _assetValues[i] = _assetValues[i] * _assetFactors[i] + _inputs.Assets[i].AddedEachMonth * _prices;
        }

        for (int i = 0; i < _owed.Length; i++)
        {
            PayDebt(i, month);
        }
    }

    /// <summary>
    /// A month's payment off a debt, interest added on what's left. One without a payment stays level.
    /// </summary>
    /// <param name="i">The debt's place in the inputs.</param>
    /// <param name="month">The month.</param>
    private void PayDebt(int i, DateOnly month)
    {
        ProjectedDebt debt = _inputs.Debts[i];

        if (_owed[i] <= 0 || debt.StaysLevel)
        {
            return;
        }

        _owed[i] -= debt.MonthlyPayment;

        if (_owed[i] > 0)
        {
            _owed[i] += DebtCalculator.MonthlyInterest(_owed[i], debt.InterestRate);

            return;
        }

        // What's paid past the end stays in hand, and the payment is free from next month
        _cash -= _owed[i];
        _owed[i] = 0;
        _payoffs.Add(new ProjectedPayoff(debt.Name, month));

        if (_addFreedPayments)
        {
            _freed += debt.MonthlyPayment;
        }
    }

    /// <summary>
    /// What a month multiplies by at a yearly rate, e.g. 1.0016 at 2%.
    /// </summary>
    /// <param name="yearlyRate">The yearly rate, as a percentage.</param>
    private static decimal MonthlyFactor(decimal yearlyRate) =>
        (decimal)Math.Pow(1 + (double)yearlyRate / 100, 1 / 12d);
}
