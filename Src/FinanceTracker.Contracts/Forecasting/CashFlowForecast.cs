using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// The user's balances forecast day by day from today, with what's safe to spend until payday.
/// </summary>
public class CashFlowForecast
{
    /// <summary>
    /// The accounts followed.
    /// </summary>
    [Description("The accounts the forecast follows")]
    public List<ForecastAccount> Accounts { get; init; } = [];

    /// <summary>
    /// Each day from today, oldest first.
    /// </summary>
    [Description("Each day from today, oldest first")]
    public List<ForecastDay> Days { get; init; } = [];

    /// <summary>
    /// The next payday, null when there's no pay to go by.
    /// </summary>
    [Description("The next payday, null when there's no pay to go by")]
    public DateOnly? NextPayday { get; init; }

    /// <summary>
    /// The last day safe to spend covers, the day before the next payday or the end of the month without one.
    /// </summary>
    [Description("The last day safe to spend covers")]
    public DateOnly SpendUntil { get; init; }

    /// <summary>
    /// The lowest balance of every account together up to <see cref="SpendUntil"/>.
    /// </summary>
    [Description("The lowest balance of every account together before the next payday")]
    public decimal LowestBalance { get; init; }

    /// <summary>
    /// The first day it's that low.
    /// </summary>
    [Description("The first day the balance is that low")]
    public DateOnly LowestOn { get; init; }

    /// <summary>
    /// The lowest balance of every account but savings together up to <see cref="SpendUntil"/>, what safe to spend
    /// goes by.
    /// </summary>
    [Description("The lowest balance of every account but savings together before the next payday")]
    public decimal LowestSpendableBalance { get; init; }

    /// <summary>
    /// The first day it's that low.
    /// </summary>
    [Description("The first day the balance without savings is that low")]
    public DateOnly LowestSpendableOn { get; init; }

    /// <summary>
    /// What can be spent each day up to <see cref="SpendUntil"/> on top of what's forecast, 0 when nothing can.
    /// </summary>
    [Description("What can be spent each day until the next payday on top of what's forecast")]
    public decimal SafeToSpendPerDay { get; init; }

    /// <summary>
    /// The first day up to <see cref="SpendUntil"/> every account but savings together is below nothing, null when it
    /// never is.
    /// </summary>
    [Description("The first day before the next payday the balance without savings is below nothing, if it is")]
    public DateOnly? FirstBelowZeroOn { get; init; }

    /// <summary>
    /// What the user wants to keep at least, taken off before safe to spend. 0 for nothing.
    /// </summary>
    [Description("What the user wants to keep at least, taken off before safe to spend")]
    public decimal KeepAtLeast { get; init; }

    /// <summary>
    /// Whether every account but savings together goes below nothing before <see cref="SpendUntil"/>.
    /// </summary>
    [Description("Whether the balance without savings goes below nothing before the next payday")]
    public bool GoesBelowZero { get; init; }
}
