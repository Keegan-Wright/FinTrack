using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// The forecast with a what if's changes, compared with it as it is.
/// </summary>
public class WhatIfResult
{
    /// <summary>
    /// The figures as they are.
    /// </summary>
    [Description("The figures as they are")]
    public required WhatIfSummary Before { get; init; }

    /// <summary>
    /// The figures with the changes.
    /// </summary>
    [Description("The figures with the changes")]
    public required WhatIfSummary After { get; init; }

    /// <summary>
    /// The forecast with the changes.
    /// </summary>
    [Description("The forecast with the changes")]
    public required CashFlowForecast Forecast { get; init; }

    /// <summary>
    /// Each savings goal with a target, when it's reached before and after.
    /// </summary>
    [Description("Each savings goal with a target, when it's reached before and after")]
    public List<WhatIfGoal> Goals { get; init; } = [];

    /// <summary>
    /// Each debt still owed, when it's paid off before and after.
    /// </summary>
    [Description("Each debt still owed, when it's paid off before and after")]
    public List<WhatIfDebt> Debts { get; init; } = [];

    /// <summary>
    /// For each change, in order, whether its bill, goal or debt has gone, so it changed nothing.
    /// </summary>
    [Description("For each change, whether what it's for has gone, so it changed nothing")]
    public List<bool> Gone { get; init; } = [];
}
