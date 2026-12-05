using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// The figures a what if compares, for the forecast as it is or with the changes.
/// </summary>
public class WhatIfSummary
{
    /// <summary>
    /// What every account together gains a month on average over the forecast, negative when it loses.
    /// </summary>
    [Description("What every account together gains a month on average, negative when it loses")]
    public decimal SurplusPerMonth { get; init; }

    /// <summary>
    /// What can be spent each day until payday.
    /// </summary>
    [Description("What can be spent each day until payday")]
    public decimal SafeToSpendPerDay { get; init; }

    /// <summary>
    /// The lowest balance of every account but savings until payday.
    /// </summary>
    [Description("The lowest balance of every account but savings until payday")]
    public decimal LowestBeforePayday { get; init; }

    /// <summary>
    /// The first day it's that low.
    /// </summary>
    [Description("The first day the balance is lowest before payday")]
    public DateOnly LowestBeforePaydayOn { get; init; }

    /// <summary>
    /// The lowest balance of every account but savings over the whole forecast.
    /// </summary>
    [Description("The lowest balance of every account but savings over the whole forecast")]
    public decimal LowestAhead { get; init; }

    /// <summary>
    /// The first day it's that low.
    /// </summary>
    [Description("The first day the balance is lowest over the whole forecast")]
    public DateOnly LowestAheadOn { get; init; }
}
