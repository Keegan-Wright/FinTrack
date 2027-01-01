using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Automation;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Notifications;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Profile;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Contracts.Tokens;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Contracts.Users;
#if FINTRACK_AI
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
#endif

namespace FinanceTracker.Client.State;

/// <summary>
/// What pages persist with <c>[PersistentState]</c>. Used through <see cref="PageStateJson"/>.
/// <c>PageStateJsonContextTests</c> checks every persisted property's type is here.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(DashboardData))]
[JsonSerializable(typeof(TransactionFilterOptions))]
[JsonSerializable(typeof(DashboardCards))]
[JsonSerializable(typeof(Asset))]
[JsonSerializable(typeof(Renewal))]
[JsonSerializable(typeof(EmergencyPack))]
[JsonSerializable(typeof(BillMonthOverview))]
[JsonSerializable(typeof(DebtDetail))]
[JsonSerializable(typeof(CashFlowForecast))]
[JsonSerializable(typeof(NotificationSettings))]
[JsonSerializable(typeof(PaydayAllocationChoices))]
[JsonSerializable(typeof(List<SharedPaydayAllocation>))]
[JsonSerializable(typeof(YourPaydayAllocation))]
[JsonSerializable(typeof(YourPay))]
[JsonSerializable(typeof(KnownPlaces))]
[JsonSerializable(typeof(ProfileDetails))]
[JsonSerializable(typeof(MonthlyReview))]
[JsonSerializable(typeof(YearInReview))]
[JsonSerializable(typeof(TaxYearSummary))]
[JsonSerializable(typeof(Rule))]
[JsonSerializable(typeof(SaveRule))]
[JsonSerializable(typeof(LinkShares))]
[JsonSerializable(typeof(TokensOverview))]
[JsonSerializable(typeof(List<Asset>))]
[JsonSerializable(typeof(List<Renewal>))]
[JsonSerializable(typeof(List<AutomationJobSummary>))]
[JsonSerializable(typeof(BackupStatus))]
[JsonSerializable(typeof(SaveBackupSettings))]
[JsonSerializable(typeof(List<Bill>))]
[JsonSerializable(typeof(List<ImportAccount>))]
[JsonSerializable(typeof(List<PastImport>))]
[JsonSerializable(typeof(List<Budget>))]
[JsonSerializable(typeof(List<BudgetAccount>))]
[JsonSerializable(typeof(List<OneOffBudgetStatus>))]
[JsonSerializable(typeof(List<CalendarItems>))]
[JsonSerializable(typeof(List<Classification>))]
[JsonSerializable(typeof(List<Debt>))]
[JsonSerializable(typeof(List<HouseholdMember>))]
[JsonSerializable(typeof(List<AccountBalanceHistory>))]
[JsonSerializable(typeof(List<Notification>))]
[JsonSerializable(typeof(List<BankConnectionSummary>))]
[JsonSerializable(typeof(List<OpenBankingProvider>))]
[JsonSerializable(typeof(List<PayPeriod>))]
[JsonSerializable(typeof(List<Rule>))]
[JsonSerializable(typeof(List<SavingsGoalAccount>))]
[JsonSerializable(typeof(List<UserLink>))]
[JsonSerializable(typeof(List<SharingActivityLine>))]
[JsonSerializable(typeof(List<SavedView>))]
[JsonSerializable(typeof(List<TransactionAccountFilter>))]
[JsonSerializable(typeof(List<UserSummary>))]
#if FINTRACK_AI
[JsonSerializable(typeof(AiModelSettings))]
[JsonSerializable(typeof(AiStatus))]
[JsonSerializable(typeof(AiConversation))]
[JsonSerializable(typeof(List<AiConversationSummary>))]
#endif
public sealed partial class PageStateJsonContext : JsonSerializerContext;
