namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// The user's balances forecast day by day, see <see cref="CashFlowForecaster"/>.
/// </summary>
/// <param name="Days">Each day from today, oldest first.</param>
/// <param name="NextPayday">The next payday, null when there's no pay to go by.</param>
/// <param name="SpendUntil">The last day safe to spend covers, the day before the next payday or the end of the
/// month without one.</param>
/// <param name="LowestBalance">The lowest balance of every account together up to <see cref="SpendUntil"/>.</param>
/// <param name="LowestOn">The first day it's that low.</param>
/// <param name="LowestSpendableBalance">The lowest balance of every account but savings together up to
/// <see cref="SpendUntil"/>, what safe to spend goes by.</param>
/// <param name="LowestSpendableOn">The first day it's that low.</param>
/// <param name="SafeToSpendPerDay">What can be spent each day up to <see cref="SpendUntil"/> on top of what's
/// forecast, 0 when nothing can.</param>
/// <param name="FirstBelowZeroOn">The first day up to <see cref="SpendUntil"/> every account but savings together is
/// below nothing, null when it never is.</param>
public sealed record CashFlowForecast(
    IReadOnlyList<ForecastDay> Days,
    DateOnly? NextPayday,
    DateOnly SpendUntil,
    decimal LowestBalance,
    DateOnly LowestOn,
    decimal LowestSpendableBalance,
    DateOnly LowestSpendableOn,
    decimal SafeToSpendPerDay,
    DateOnly? FirstBelowZeroOn)
{
    /// <summary>
    /// Whether every account but savings together goes below nothing before <see cref="SpendUntil"/>.
    /// </summary>
    public bool GoesBelowZero => FirstBelowZeroOn is not null;
}
