namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// What <see cref="ForecastWhatIf"/> needs besides the forecast's inputs to apply changes.
/// </summary>
/// <param name="MonthlyDays">The days money put towards a goal or debt each month goes, each payday ahead or the first
/// of each month without pay.</param>
/// <param name="SpendingAccountId">The account spending and money put aside come out of, null when there's
/// none.</param>
/// <param name="Goals">The user's savings goals, by id.</param>
/// <param name="Debts">The user's debts, by id.</param>
public sealed record WhatIfContext(
    IReadOnlyList<DateOnly> MonthlyDays,
    Guid? SpendingAccountId,
    IReadOnlyDictionary<Guid, WhatIfTarget> Goals,
    IReadOnlyDictionary<Guid, WhatIfTarget> Debts);
