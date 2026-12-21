namespace FinanceTracker.Contracts.Api;

/// <summary>
/// Where each service's endpoints live, relative to the app's base address. The server maps its endpoint groups at
/// these and the front end's HTTP clients call under them. The integration tests call every endpoint through those
/// clients, which catches the paths within a group drifting apart.
/// </summary>
/// <remarks>
/// Every endpoint needs a signed in user and the <see cref="ApiHeaders.Request"/> header, and acts for that user
/// only. Lists stream as JSON arrays.
/// </remarks>
public static class ApiRoutes
{
    /// <summary>
    /// <see cref="Services.IAccountService"/>.
    /// </summary>
    public const string Accounts = "api/accounts";

    /// <summary>
    /// The background jobs of <see cref="Services.IAutomationService"/>, admins only.
    /// </summary>
    public const string AutomationJobs = "api/automation/jobs";

    /// <summary>
    /// The background jobs' runs, from <see cref="Services.IAutomationService"/>, admins only.
    /// </summary>
    public const string AutomationRuns = "api/automation/runs";

    /// <summary>
    /// The user's own syncs, from <see cref="Services.IAutomationService"/>.
    /// </summary>
    public const string Sync = "api/sync";

    /// <summary>
    /// Scheduled backups, from <see cref="Services.IBackupService"/>, admins only.
    /// </summary>
    public const string Backups = "api/backups";

    /// <summary>
    /// <see cref="Services.IAssetsService"/>.
    /// </summary>
    public const string Assets = "api/assets";

    /// <summary>
    /// <see cref="Services.IRenewalsService"/>.
    /// </summary>
    public const string Renewals = "api/renewals";

    /// <summary>
    /// <see cref="Services.IBillsService"/>.
    /// </summary>
    public const string Bills = "api/bills";

    /// <summary>
    /// <see cref="Services.IBudgetsService"/>.
    /// </summary>
    public const string Budgets = "api/budgets";

    /// <summary>
    /// <see cref="Services.ICalendarService"/>.
    /// </summary>
    public const string Calendar = "api/calendar";

    /// <summary>
    /// <see cref="Services.IClassificationService"/>.
    /// </summary>
    public const string Classifications = "api/classifications";

    /// <summary>
    /// <see cref="Services.IDashboardService"/>.
    /// </summary>
    public const string Dashboard = "api/dashboard";

    /// <summary>
    /// <see cref="Services.IDashboardLayoutService"/>.
    /// </summary>
    public const string DashboardLayout = "api/dashboard-layout";

    /// <summary>
    /// <see cref="Services.IDebtsService"/>.
    /// </summary>
    public const string Debts = "api/debts";

    /// <summary>
    /// <see cref="Services.IExportsService"/>.
    /// </summary>
    public const string Exports = "api/exports";

    /// <summary>
    /// <see cref="Services.IHouseholdMemberService"/>.
    /// </summary>
    public const string HouseholdMembers = "api/household-members";

    /// <summary>
    /// <see cref="Services.INotificationsService"/>.
    /// </summary>
    public const string Notifications = "api/notifications";

    /// <summary>
    /// <see cref="Services.IPushService"/>.
    /// </summary>
    public const string Push = "api/notifications/push";

    /// <summary>
    /// <see cref="Services.ISharingService"/>'s links with other users.
    /// </summary>
    public const string SharingLinks = "api/sharing/links";

    /// <summary>
    /// <see cref="Services.ISharingService"/>'s people the user is linked with, names only.
    /// </summary>
    public const string SharingPeople = "api/sharing/people";

    /// <summary>
    /// <see cref="Services.ISharingService"/>'s Including household or Just me choice.
    /// </summary>
    public const string SharingView = "api/sharing/view";

    /// <summary>
    /// <see cref="Services.IUsersService"/>, admins only.
    /// </summary>
    public const string Users = "api/users";

    /// <summary>
    /// <see cref="Services.IProfileService"/>.
    /// </summary>
    public const string Profile = "api/profile";

    /// <summary>
    /// <see cref="Services.IPasskeyService"/>.
    /// </summary>
    public const string Passkeys = "api/profile/passkeys";

    /// <summary>
    /// <see cref="Services.ITokensService"/>, which a token can't reach.
    /// </summary>
    public const string Tokens = "api/tokens";

    /// <summary>
    /// <see cref="Services.IClientErrorsService"/>.
    /// </summary>
    public const string ClientErrors = "api/client-errors";

    /// <summary>
    /// <see cref="Services.INetWorthService"/>.
    /// </summary>
    public const string NetWorth = "api/net-worth";

    /// <summary>
    /// <see cref="Services.IForecastService"/>.
    /// </summary>
    public const string Forecast = "api/forecast";

    /// <summary>
    /// <see cref="Services.IForecastScenariosService"/>.
    /// </summary>
    public const string ForecastScenarios = "api/forecast/scenarios";

    /// <summary>
    /// <see cref="Services.IDocumentsService"/>, a document and its file. A transaction's are under
    /// <see cref="Transactions"/>.
    /// </summary>
    public const string Documents = "api/documents";

    /// <summary>
    /// <see cref="Services.IImportsService"/>.
    /// </summary>
    public const string Imports = "api/imports";

    /// <summary>
    /// <see cref="Services.ITaxYearService"/>.
    /// </summary>
    public const string TaxYear = "api/tax-year";

    /// <summary>
    /// <see cref="Services.IYearlyCostsService"/>.
    /// </summary>
    public const string YearlyCosts = "api/yearly-costs";

    /// <summary>
    /// <see cref="Services.IPayPeriodsService"/>.
    /// </summary>
    public const string PayPeriods = "api/pay-periods";

    /// <summary>
    /// <see cref="Services.IPaydayAllocationService"/>.
    /// </summary>
    public const string PaydayAllocation = "api/payday-allocation";

    /// <summary>
    /// <see cref="Services.IOpenBankingService"/>.
    /// </summary>
    public const string OpenBanking = "api/open-banking";

    /// <summary>
    /// <see cref="Services.IReportService"/>. Each report is a POST taking the same
    /// <see cref="Transactions.FilterTransactions"/> body.
    /// </summary>
    public const string Reports = "api/reports";

    /// <summary>
    /// <see cref="Services.IReviewService"/>.
    /// </summary>
    public const string Reviews = "api/reviews";

    /// <summary>
    /// <see cref="Services.IHealthService"/>.
    /// </summary>
    public const string Health = "api/health";

    /// <summary>
    /// <see cref="Services.IPlacesService"/>.
    /// </summary>
    public const string Places = "api/places";

    /// <summary>
    /// Money the user expects back.
    /// </summary>
    public const string MoneyOwed = "api/money-owed";

    /// <summary>
    /// <see cref="Services.ISettleUpService"/>.
    /// </summary>
    public const string SettleUp = "api/settle-up";

    /// <summary>
    /// <see cref="Services.ISavedViewsService"/>.
    /// </summary>
    public const string SavedViews = "api/saved-views";

    /// <summary>
    /// <see cref="Services.ISearchService"/>.
    /// </summary>
    public const string Search = "api/search";

    /// <summary>
    /// <see cref="Services.ISharingService"/>'s changes others made to the user's things.
    /// </summary>
    public const string SharingActivity = "api/sharing/activity";

    /// <summary>
    /// <see cref="Services.IRulesService"/>.
    /// </summary>
    public const string Rules = "api/rules";

    /// <summary>
    /// <see cref="Services.ISavingsGoalsService"/>.
    /// </summary>
    public const string SavingsGoals = "api/savings-goals";

    /// <summary>
    /// <see cref="Services.ITransactionsService"/>.
    /// </summary>
    public const string Transactions = "api/transactions";

    /// <summary>
    /// <see cref="Services.ITransfersService"/>.
    /// </summary>
    public const string Transfers = "api/transfers";
}
