using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// One run of a projection, month by month. Works in the money of each month, and gives its figures in today's money.
/// </summary>
internal sealed class ProjectionRun
{
    private readonly IReadOnlyList<ProjectedAsset> _assets;
    private readonly double[] _values;
    private readonly double[] _added;
    private double _cash;

    /// <param name="inputs">What it starts from.</param>
    public ProjectionRun(ProjectionInputs inputs)
    {
        _assets = inputs.Assets;
        _values = inputs.Assets.Select(static x => (double)x.Value).ToArray();
        _added = inputs.Assets.Select(static x => (double)x.AddedEachMonth).ToArray();
        _cash = (double)inputs.Cash;
    }

    /// <summary>
    /// Net worth at the end of <paramref name="month"/>, in today's money.
    /// </summary>
    /// <param name="month">The month it's got to.</param>
    public double NetWorth(ProjectionMonth month) => (_cash + _values.Sum() - month.Owed) / month.Prices;

    /// <summary>
    /// Net worth at the end of <paramref name="month"/> in today's money, the home and the mortgages on it left out.
    /// </summary>
    /// <param name="month">The month it's got to.</param>
    public double WithoutHome(ProjectionMonth month)
    {
        double held = _cash;

        for (int i = 0; i < _values.Length; i++)
        {
            if (!_assets[i].IsHome)
            {
                held += _values[i];
            }
        }

        return (held - (month.Owed - month.OwedOnHome)) / month.Prices;
    }

    /// <summary>
    /// Moves on a month. Cash and assets grow and are added to, then what's planned is taken out.
    /// </summary>
    /// <param name="month">The month it moves to.</param>
    /// <param name="growth">What each kind multiplies by, by the kind's number.</param>
    public void Step(ProjectionMonth month, ReadOnlySpan<double> growth)
    {
        _cash = _cash * growth[(int)AssetKind.Cash] + month.IntoCash;

        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = _values[i] * growth[(int)_assets[i].Kind] + _added[i] * month.IntoAssets;
        }

        foreach (ProjectionWithdrawal withdrawal in month.Withdrawals)
        {
            TakeOut(withdrawal, (double)withdrawal.Amount * month.Prices);
        }
    }

    /// <summary>
    /// Takes a withdrawal from every asset of its kind, the same share of each. Cash covers what they can't.
    /// </summary>
    /// <param name="withdrawal">The withdrawal.</param>
    /// <param name="amount">How much, in the month's money.</param>
    private void TakeOut(ProjectionWithdrawal withdrawal, double amount)
    {
        double taken = 0;

        if (withdrawal.TakenFrom != AssetKind.Cash)
        {
            taken = TakeFromKind(withdrawal.TakenFrom, amount);
        }

        _cash += taken;

        if (!withdrawal.IsKeptAsCash)
        {
            _cash -= amount;
        }
    }

    /// <summary>
    /// Takes up to <paramref name="amount"/> from the assets of a kind, and says how much there was to take.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="amount">The most to take.</param>
    private double TakeFromKind(AssetKind kind, double amount)
    {
        double held = 0;

        for (int i = 0; i < _values.Length; i++)
        {
            if (_assets[i].Kind == kind)
            {
                held += _values[i];
            }
        }

        if (held <= 0)
        {
            return 0;
        }

        double taken = Math.Min(amount, held);

        for (int i = 0; i < _values.Length; i++)
        {
            if (_assets[i].Kind == kind)
            {
                _values[i] -= _values[i] / held * taken;
            }
        }

        return taken;
    }
}
