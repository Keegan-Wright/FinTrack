#if DEBUG
namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// The Debug page's test carry-over budget, one starting months back, so budgets have finished months to cache.
/// </summary>
public static class TestCarryOverBudget
{
    /// <summary>
    /// What it's called, so it can be found among the user's budgets and removed.
    /// </summary>
    public const string Name = "Test carry-over";

    /// <summary>
    /// How many months before the current one it starts.
    /// </summary>
    public const int MonthsBack = 6;

    /// <summary>
    /// What it allows each month.
    /// </summary>
    public const decimal MonthlyLimit = 500m;
}
#endif
