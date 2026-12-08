namespace FinanceTracker.Ai.Tools;

/// <summary>
/// The FinTrack pages a tool's result can be checked on, as paths from the app's root.
/// </summary>
internal static class ToolLinks
{
    /// <summary>
    /// The transactions page.
    /// </summary>
    public const string Transactions = "/Transactions";

    /// <summary>
    /// The report of money in and out over time.
    /// </summary>
    public const string ReportOverTime = "/Reports";

    /// <summary>
    /// The report broken down by tag.
    /// </summary>
    public const string ReportByTag = "/Reports/tags";

    /// <summary>
    /// The report broken down by account.
    /// </summary>
    public const string ReportByAccount = "/Reports/accounts";

    /// <summary>
    /// The accounts page.
    /// </summary>
    public const string Accounts = "/Accounts";

    /// <summary>
    /// The budgets page.
    /// </summary>
    public const string Budgets = "/Budgets";

    /// <summary>
    /// The bills page.
    /// </summary>
    public const string Bills = "/Bills";

    /// <summary>
    /// The debts page.
    /// </summary>
    public const string Debts = "/Debts";

    /// <summary>
    /// The savings goals page.
    /// </summary>
    public const string SavingsGoals = "/SavingsGoals";

    /// <summary>
    /// The net worth page.
    /// </summary>
    public const string NetWorth = "/NetWorth";

    /// <summary>
    /// The calendar page.
    /// </summary>
    public const string Calendar = "/Calendar";

    /// <summary>
    /// The rules page.
    /// </summary>
    public const string Rules = "/Rules";

    /// <summary>
    /// The payday allocation page.
    /// </summary>
    public const string PaydayAllocation = "/PaydayAllocation";

    /// <summary>
    /// The cash flow forecast page.
    /// </summary>
    public const string Forecast = "/Forecast";

    /// <summary>
    /// Money the user expects back.
    /// </summary>
    public const string MoneyOwed = "/Owed";

    /// <summary>
    /// The dashboard, the app's home page. Last in <see cref="All"/>, as every path ends the same way it does.
    /// </summary>
    public const string Dashboard = "/";

    /// <summary>
    /// Every page above.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Transactions, ReportOverTime, ReportByTag, ReportByAccount, Accounts, Budgets, Bills, Debts, SavingsGoals,
        NetWorth, Calendar, Rules, PaydayAllocation, Forecast, MoneyOwed, Dashboard
    ];
}
