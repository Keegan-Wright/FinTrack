using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinanceTracker.Client.State;

/// <summary>
/// What pages persist with <c>[PersistentState]</c>. Used through <see cref="PageStateJson"/>.
/// <c>PageStateJsonContextTests</c> checks every persisted property's type is here.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FinanceTracker.Client.Components.Dashboard.DashboardData))]
[JsonSerializable(typeof(FinanceTracker.Client.Components.Transactions.TransactionFilterOptions))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Dashboard.DashboardCards))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Assets.Asset))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Bills.BillMonthOverview))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Debts.DebtDetail))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Forecasting.CashFlowForecast))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Notifications.NotificationSettings))]
[JsonSerializable(typeof(FinanceTracker.Contracts.PaydayAllocations.PaydayAllocationChoices))]
[JsonSerializable(typeof(FinanceTracker.Contracts.PaydayAllocations.YourPaydayAllocation))]
[JsonSerializable(typeof(FinanceTracker.Contracts.PayPeriods.YourPay))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Places.KnownPlaces))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Profile.ProfileDetails))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Reviews.MonthlyReview))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Reviews.YearInReview))]
[JsonSerializable(typeof(FinanceTracker.Contracts.TaxYears.TaxYearSummary))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Rules.Rule))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Rules.SaveRule))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Sharing.LinkShares))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Tokens.TokensOverview))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Assets.Asset>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Automation.AutomationJobSummary>))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Backups.BackupStatus))]
[JsonSerializable(typeof(FinanceTracker.Contracts.Backups.SaveBackupSettings))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Bills.Bill>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Imports.ImportAccount>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Budgets.Budget>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Budgets.BudgetAccount>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Calendar.CalendarItems>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Classifications.Classification>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Debts.Debt>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.HouseholdMember.HouseholdMember>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.NetWorth.AccountBalanceHistory>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Notifications.Notification>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.OpenBanking.BankConnectionSummary>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.OpenBanking.OpenBankingProvider>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.PayPeriods.PayPeriod>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Rules.Rule>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.SavingsGoals.SavingsGoalAccount>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Sharing.UserLink>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Sharing.SharingActivityLine>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.SavedViews.SavedView>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Transactions.TransactionAccountFilter>))]
[JsonSerializable(typeof(List<FinanceTracker.Contracts.Users.UserSummary>))]
#if FINTRACK_AI
[JsonSerializable(typeof(FinanceTracker.Ai.Contracts.AiModelSettings))]
[JsonSerializable(typeof(FinanceTracker.Ai.Contracts.AiStatus))]
[JsonSerializable(typeof(FinanceTracker.Ai.Contracts.Chat.AiConversation))]
[JsonSerializable(typeof(List<FinanceTracker.Ai.Contracts.Chat.AiConversationSummary>))]
#endif
public sealed partial class PageStateJsonContext : JsonSerializerContext;
