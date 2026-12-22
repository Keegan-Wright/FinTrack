using FinanceTracker.Client.Layout;
using MudBlazor;

namespace FinanceTracker.Client.Components.Search;

/// <summary>
/// The pages search finds, those in the menu plus the profile. <c>AppPagesTests</c> checks every menu link is here.
/// </summary>
public static class AppPages
{
    /// <summary>
    /// Every page, in the menu's order.
    /// </summary>
    public static IReadOnlyList<AppPage> All { get; } =
    [
        new("Dashboard", "", Icons.Material.Outlined.Dashboard, "Home", ["home", "overview"]),
        new("Review transfers", NavMenu.TransfersReviewPath, Icons.Material.Outlined.FactCheck, "To review",
            ["transfers"]),
        new("Review subscriptions", NavMenu.SubscriptionsReviewPath, Icons.Material.Outlined.Subscriptions,
            "To review", ["subscriptions"]),

        new("Accounts", "Accounts", Icons.Material.Outlined.AccountBalance, NavMenu.MoneySection,
            ["balances", "banks"]),
        new("Transactions", "Transactions", Icons.Material.Outlined.ReceiptLong, NavMenu.MoneySection,
            ["payments", "spending"]),
        new("Documents", "Documents", Icons.Material.Outlined.Description, NavMenu.MoneySection,
            ["receipts", "warranties", "files"]),
        new("Budgets", "Budgets", Icons.Material.Outlined.AccountBalanceWallet, NavMenu.MoneySection, ["limits"]),
        new("Savings goals", "SavingsGoals", Icons.Material.Outlined.Savings, NavMenu.MoneySection, ["saving"]),
        new("Bills", "Bills", Icons.Material.Outlined.EventRepeat, NavMenu.MoneySection,
            ["subscriptions", "yearly costs", "direct debits"]),
        new("Debts", "Debts", Icons.Material.Outlined.CreditScore, NavMenu.MoneySection, ["loans", "cards"]),
        new("Assets", "Assets", Icons.Material.Outlined.Home, NavMenu.MoneySection, ["house", "mortgage", "car"]),
        new("Renewals", "Renewals", Icons.Material.Outlined.Autorenew, NavMenu.MoneySection,
            ["insurance", "mot", "passport", "policies"]),
        new("Owed to you", "Owed", Icons.Material.Outlined.CurrencyExchange, NavMenu.MoneySection,
            ["money back", "refunds"]),
        new("Settle up", "SettleUp", Icons.Material.Outlined.Balance, NavMenu.MoneySection, ["household", "split"]),
        new("Tags", "Classifications", Icons.Material.Outlined.Sell, NavMenu.MoneySection, ["classifications"]),
        new("Rules", "Rules", Icons.Material.Outlined.Rule, NavMenu.MoneySection, ["automatic"]),
        new("Calendar", "Calendar", Icons.Material.Outlined.CalendarMonth, NavMenu.MoneySection, ["month"]),

        new("Forecast", "Forecast", Icons.Material.Outlined.QueryStats, NavMenu.PlanningSection,
            ["cash flow", "safe to spend", "what if"]),
        new("Payday allocation", "PaydayAllocation", Icons.Material.Outlined.CallSplit, NavMenu.PlanningSection,
            ["payday", "pay"]),

        new("Net worth", "NetWorth", Icons.Material.Outlined.ShowChart, NavMenu.InsightsSection, ["wealth"]),
        new("Reports", "Reports", Icons.Material.Outlined.Insights, NavMenu.InsightsSection,
            ["insights", "trends", "places"]),
        new("Monthly review", "MonthlyReview", Icons.Material.Outlined.EventNote, NavMenu.InsightsSection,
            ["month"]),
        new("Year in review", "YearInReview", Icons.Material.Outlined.DateRange, NavMenu.InsightsSection, ["year"]),
        new("Tax year", "TaxYear", Icons.Material.Outlined.AccountBalanceWallet, NavMenu.InsightsSection,
            ["isa", "allowance"]),

        new("Bank connections", "ProviderSetup", Icons.Material.Outlined.AccountTree, NavMenu.SettingsSection,
            ["banks", "connect", "renew"]),
        new("Household", "HouseholdMembers", Icons.Material.Outlined.People, NavMenu.SettingsSection,
            ["members", "people"]),
        new("Sharing", "Sharing", Icons.Material.Outlined.Handshake, NavMenu.SettingsSection, ["share", "invite"]),
        new("Notifications", NavMenu.NotificationsPath, Icons.Material.Outlined.Notifications,
            NavMenu.SettingsSection, ["alerts", "recent"]),
        new("Notification settings", NavMenu.NotificationSettingsPath, Icons.Material.Outlined.Notifications,
            NavMenu.SettingsSection, ["alerts", "email", "webhook", "push"]),
        new("Your data", "YourData", Icons.Material.Outlined.SaveAlt, NavMenu.SettingsSection,
            ["export", "backup", "download"]),
        new("API tokens", "ApiTokens", Icons.Material.Outlined.Key, NavMenu.SettingsSection, ["tokens", "mcp"]),
        new("Your profile", "YourProfile", Icons.Material.Outlined.Person, NavMenu.SettingsSection,
            ["account", "password", "two-factor", "passkeys"]),

        new("Automation", "Automation", Icons.Material.Outlined.Schedule, NavMenu.AdminSettingsSection,
            ["jobs", "schedules", "sync"], AdminOnly: true),
        new("Users", "Users", Icons.Material.Outlined.ManageAccounts, NavMenu.AdminSettingsSection,
            ["admin", "people", "invite"], AdminOnly: true),
#if DEBUG

        // Debug builds only, as the menu's link is
        new("Debug tools", "Debug", Icons.Material.Outlined.BugReport, NavMenu.DebugSection,
            ["debug", "test data", "test history"])
#endif
    ];
}
