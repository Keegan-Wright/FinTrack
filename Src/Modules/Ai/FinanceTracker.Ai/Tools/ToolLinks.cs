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
    /// The reports page's trends.
    /// </summary>
    public const string ReportTrends = "/Reports/trends";

    /// <summary>
    /// The reports page's two months compared.
    /// </summary>
    public const string ReportCompare = "/Reports/compare";

    /// <summary>
    /// The reports page's needs and wants.
    /// </summary>
    public const string ReportGroups = "/Reports/groups";

    /// <summary>
    /// The reports page's places.
    /// </summary>
    public const string ReportPlaces = "/Reports/places";

    /// <summary>
    /// The reports page's inflation.
    /// </summary>
    public const string ReportInflation = "/Reports/inflation";

    /// <summary>
    /// The reports page's spending by day.
    /// </summary>
    public const string ReportCalendar = "/Reports/calendar";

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
    /// The assets page.
    /// </summary>
    public const string Assets = "/Assets";

    /// <summary>
    /// The renewals page.
    /// </summary>
    public const string Renewals = "/Renewals";

    /// <summary>
    /// The savings goals page.
    /// </summary>
    public const string SavingsGoals = "/SavingsGoals";

    /// <summary>
    /// The net worth page.
    /// </summary>
    public const string NetWorth = "/NetWorth";

    /// <summary>
    /// The net worth page's Looking ahead tab.
    /// </summary>
    public const string NetWorthAhead = "/NetWorth/ahead";

    /// <summary>
    /// The calendar page.
    /// </summary>
    public const string Calendar = "/Calendar";

    /// <summary>
    /// The rules page.
    /// </summary>
    public const string Rules = "/Rules";

    /// <summary>
    /// The rule editor, for a new rule.
    /// </summary>
    public const string NewRule = "/Rules/new";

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
    /// What's owed between the user and the people in their household.
    /// </summary>
    public const string SettleUp = "/SettleUp";

    /// <summary>
    /// The dashboard, the app's home page. Last in <see cref="All"/>, as every path ends the same way it does.
    /// </summary>
    public const string Dashboard = "/";

    /// <summary>
    /// Every page above.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Transactions, ReportOverTime, ReportByTag, ReportByAccount, ReportTrends, ReportCompare, ReportGroups,
        ReportPlaces, ReportInflation, ReportCalendar, Accounts, Budgets, Bills, Debts, Assets, Renewals,
        SavingsGoals, NetWorth, NetWorthAhead, Calendar, NewRule, Rules, PaydayAllocation, Forecast, MoneyOwed,
        SettleUp, Dashboard
    ];
}
