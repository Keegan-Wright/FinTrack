using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Automation;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Diagnostics;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.Notifications;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Profile;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Contracts.Tokens;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Contracts.Users;
using FinanceTracker.Contracts.YearlyCosts;

namespace FinanceTracker.Contracts.Api;

/// <summary>
/// What the API sends and receives. Used through <see cref="ApiJson"/>.
/// <c>ApiJsonContextTests</c> checks every type the services send or return is here.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(AccountAndTransactions))]
[JsonSerializable(typeof(AccountBalanceHistory))]
[JsonSerializable(typeof(AddClassifications))]
[JsonSerializable(typeof(AddCustomClassificationsToTransaction))]
[JsonSerializable(typeof(AddHouseholdMember))]
[JsonSerializable(typeof(AddPasskey))]
[JsonSerializable(typeof(AddPushDevice))]
[JsonSerializable(typeof(AddVendor))]
[JsonSerializable(typeof(AdminChange))]
[JsonSerializable(typeof(Asset))]
[JsonSerializable(typeof(Renewal))]
[JsonSerializable(typeof(EmergencyPack))]
[JsonSerializable(typeof(SaveEmergencyPack))]
[JsonSerializable(typeof(ExportEmergencyPack))]
[JsonSerializable(typeof(List<Renewal>))]
[JsonSerializable(typeof(SaveRenewal))]
[JsonSerializable(typeof(RenewRenewal))]
[JsonSerializable(typeof(AuthenticatorSetup))]
[JsonSerializable(typeof(AutomationCron))]
[JsonSerializable(typeof(AutomationJobSummary))]
[JsonSerializable(typeof(AutomationRunPage))]
[JsonSerializable(typeof(BackupStatus))]
[JsonSerializable(typeof(BalancePoint))]
[JsonSerializable(typeof(List<BalancePoint>))]
[JsonSerializable(typeof(BankConnectionSummary))]
[JsonSerializable(typeof(BankConnectionRemoved))]
[JsonSerializable(typeof(Bill))]
[JsonSerializable(typeof(BillMonthOverview))]
[JsonSerializable(typeof(BillSuggestion))]
[JsonSerializable(typeof(Budget))]
[JsonSerializable(typeof(BudgetAccount))]
[JsonSerializable(typeof(BudgetMonthOverview))]
[JsonSerializable(typeof(BudgetMove))]
[JsonSerializable(typeof(List<OneOffBudgetStatus>))]
[JsonSerializable(typeof(CalendarEvent))]
[JsonSerializable(typeof(CalendarItems))]
[JsonSerializable(typeof(CashFlowForecast))]
[JsonSerializable(typeof(CategoryComparison))]
[JsonSerializable(typeof(CategoryTrendsReport))]
[JsonSerializable(typeof(ChangeKeepAtLeast))]
[JsonSerializable(typeof(TryWhatIf))]
[JsonSerializable(typeof(WhatIfResult))]
[JsonSerializable(typeof(ForecastScenario))]
[JsonSerializable(typeof(SaveForecastScenario))]
[JsonSerializable(typeof(YearlyCosts.YearlyCosts))]
[JsonSerializable(typeof(SaveYearlyCostGoal))]
[JsonSerializable(typeof(MonthlyReview))]
[JsonSerializable(typeof(YearInReview))]
[JsonSerializable(typeof(ChangeAccountSavings))]
[JsonSerializable(typeof(ChangeAccountShares))]
[JsonSerializable(typeof(ChangeAlertSettings))]
[JsonSerializable(typeof(ChangeBankClassification))]
[JsonSerializable(typeof(ChangeTransactionBelonging))]
[JsonSerializable(typeof(ChangeTransactionNote))]
[JsonSerializable(typeof(ChangeEmail))]
[JsonSerializable(typeof(ChangeItemShares))]
[JsonSerializable(typeof(ChangeLockScreen))]
[JsonSerializable(typeof(ChangeNotificationSettings))]
[JsonSerializable(typeof(ChangePassword))]
[JsonSerializable(typeof(ChangeSharingView))]
[JsonSerializable(typeof(ChangeTagGroup))]
[JsonSerializable(typeof(ChooseIncome))]
[JsonSerializable(typeof(Classification))]
[JsonSerializable(typeof(ClientError))]
[JsonSerializable(typeof(CompareCategories))]
[JsonSerializable(typeof(ConfirmPassword))]
[JsonSerializable(typeof(CreateToken))]
[JsonSerializable(typeof(Debt))]
[JsonSerializable(typeof(DebtDetail))]
[JsonSerializable(typeof(DebtForecast))]
[JsonSerializable(typeof(DebtPayoffPlan))]
[JsonSerializable(typeof(DebtPayoffSettings))]
[JsonSerializable(typeof(EnableAuthenticator))]
[JsonSerializable(typeof(ExportBackup))]
[JsonSerializable(typeof(ExportReport))]
[JsonSerializable(typeof(FilterTransactions))]
[JsonSerializable(typeof(GetClassification))]
[JsonSerializable(typeof(HealthFigures))]
[JsonSerializable(typeof(KnownPlaces))]
[JsonSerializable(typeof(InflationReport))]
[JsonSerializable(typeof(PlacesReport))]
[JsonSerializable(typeof(RenamePlace))]
[JsonSerializable(typeof(RenamedPlace))]
[JsonSerializable(typeof(ResetPlace))]
[JsonSerializable(typeof(HouseholdIncome))]
[JsonSerializable(typeof(HouseholdMember.HouseholdMember))]
[JsonSerializable(typeof(HouseholdMemberRecognitionSaved))]
[JsonSerializable(typeof(Income))]
[JsonSerializable(typeof(InviteOutcome))]
[JsonSerializable(typeof(InviteToShare))]
[JsonSerializable(typeof(LinkHouseholdMember))]
[JsonSerializable(typeof(LinkShares))]
[JsonSerializable(typeof(MergeJointAccounts))]
[JsonSerializable(typeof(NewAsset))]
[JsonSerializable(typeof(NetWorthHistory))]
[JsonSerializable(typeof(NetWorthProjection))]
[JsonSerializable(typeof(ProjectionSettings))]
[JsonSerializable(typeof(ProjectionWhatIf))]
[JsonSerializable(typeof(Notification))]
[JsonSerializable(typeof(NotificationSettings))]
[JsonSerializable(typeof(OpenBankingProvider))]
[JsonSerializable(typeof(PasskeyChange))]
[JsonSerializable(typeof(PasskeySummary))]
[JsonSerializable(typeof(List<PasskeySummary>))]
[JsonSerializable(typeof(PayBill))]
[JsonSerializable(typeof(PayDebt))]
[JsonSerializable(typeof(PayIntoAsset))]
[JsonSerializable(typeof(PayPeriod))]
[JsonSerializable(typeof(List<PayPeriod>))]
[JsonSerializable(typeof(ProfileChange))]
[JsonSerializable(typeof(ProfileDetails))]
[JsonSerializable(typeof(ProviderSetupUrl))]
[JsonSerializable(typeof(ChangeConnectionSync))]
#if DEBUG
[JsonSerializable(typeof(MoveTestConsentEnd))]
#endif
[JsonSerializable(typeof(PushDeviceAdded))]
[JsonSerializable(typeof(PushSettings))]
[JsonSerializable(typeof(RenameClassification))]
[JsonSerializable(typeof(RenamePasskey))]
[JsonSerializable(typeof(ReorderRules))]
[JsonSerializable(typeof(ResetLink))]
[JsonSerializable(typeof(Rule))]
[JsonSerializable(typeof(RulePreview))]
[JsonSerializable(typeof(SaveBackupSettings))]
[JsonSerializable(typeof(SaveBill))]
[JsonSerializable(typeof(MoveBudgetMoney))]
[JsonSerializable(typeof(SaveBudget))]
[JsonSerializable(typeof(SaveAsset))]
[JsonSerializable(typeof(SaveCalendarEvent))]
[JsonSerializable(typeof(SaveDebt))]
[JsonSerializable(typeof(SaveRule))]
[JsonSerializable(typeof(SaveSavingsGoal))]
[JsonSerializable(typeof(SavingsGoal))]
[JsonSerializable(typeof(SavingsGoalAccount))]
[JsonSerializable(typeof(SetWebhook))]
[JsonSerializable(typeof(SharingView))]
[JsonSerializable(typeof(SpentInAccountReport))]
[JsonSerializable(typeof(SpentInCategoryReport))]
[JsonSerializable(typeof(SpentInTimePeriod))]
[JsonSerializable(typeof(SpentInTimePeriodReport))]
[JsonSerializable(typeof(SplitTransaction))]
[JsonSerializable(typeof(TagGroupReport))]
[JsonSerializable(typeof(SpendingCalendar))]
[JsonSerializable(typeof(OwedMoney))]
[JsonSerializable(typeof(ExpectMoneyBack))]
[JsonSerializable(typeof(TickOffMoneyBack))]
[JsonSerializable(typeof(MoneyInChoice))]
[JsonSerializable(typeof(SettleUpPerson))]
[JsonSerializable(typeof(RecordSettlement))]
[JsonSerializable(typeof(SavedView))]
[JsonSerializable(typeof(ChangeTransactions))]
[JsonSerializable(typeof(ChangedTransactions))]
[JsonSerializable(typeof(List<SavedView>))]
[JsonSerializable(typeof(SaveSavedView))]
[JsonSerializable(typeof(List<SearchName>))]
[JsonSerializable(typeof(RememberSearch))]
[JsonSerializable(typeof(DashboardCards))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(SetAssetValue))]
[JsonSerializable(typeof(SharingActivityLine))]
[JsonSerializable(typeof(TagGroupSplit))]
[JsonSerializable(typeof(TokenCreation))]
[JsonSerializable(typeof(TokensOverview))]
[JsonSerializable(typeof(Transaction))]
[JsonSerializable(typeof(List<Transaction>))]
[JsonSerializable(typeof(TransactionAccountFilter))]
[JsonSerializable(typeof(TransactionCategoryFilter))]
[JsonSerializable(typeof(TransactionPage))]
[JsonSerializable(typeof(TransactionPageRequest))]
[JsonSerializable(typeof(TransactionProviderFilter))]
[JsonSerializable(typeof(TransactionTagFilter))]
[JsonSerializable(typeof(TransactionTypeFilter))]
[JsonSerializable(typeof(TrendCategories))]
[JsonSerializable(typeof(TwoFactorChange))]
[JsonSerializable(typeof(TwoFactorStatus))]
[JsonSerializable(typeof(UpcomingPayment))]
[JsonSerializable(typeof(UpdateCronJob))]
[JsonSerializable(typeof(UpdateHouseholdMember))]
[JsonSerializable(typeof(UpdateHouseholdMemberRecognition))]
[JsonSerializable(typeof(UpdateOwnIncome))]
[JsonSerializable(typeof(UserLink))]
[JsonSerializable(typeof(UserSummary))]
[JsonSerializable(typeof(WebhookChange))]
[JsonSerializable(typeof(YourPay))]
[JsonSerializable(typeof(YourPaydayAllocation))]
[JsonSerializable(typeof(SavePaydayAllocation))]
[JsonSerializable(typeof(PaydayAllocationChoices))]
[JsonSerializable(typeof(List<SharedPaydayAllocation>))]
[JsonSerializable(typeof(TickPaydayLine))]
[JsonSerializable(typeof(ChangePaydayLineAmount))]
[JsonSerializable(typeof(TaxYearSummary))]
[JsonSerializable(typeof(ChangeTaxYearAllowances))]
[JsonSerializable(typeof(ChangeIsaPaidElsewhere))]
[JsonSerializable(typeof(ChangeAccountIsa))]
[JsonSerializable(typeof(ChangeTransactionInterest))]
[JsonSerializable(typeof(ChangePurchaseDates))]
[JsonSerializable(typeof(Document))]
[JsonSerializable(typeof(ChangeDocumentKind))]
[JsonSerializable(typeof(DocumentedTransaction))]
[JsonSerializable(typeof(List<DocumentedTransaction>))]
[JsonSerializable(typeof(List<Document>))]
[JsonSerializable(typeof(ImportOptions))]
[JsonSerializable(typeof(AppExportSummary))]
[JsonSerializable(typeof(AppImportOptions))]
[JsonSerializable(typeof(AppImportPreview))]
[JsonSerializable(typeof(AppImportResult))]
[JsonSerializable(typeof(ImportPreview))]
[JsonSerializable(typeof(List<ImportAccount>))]
[JsonSerializable(typeof(ImportResult))]
[JsonSerializable(typeof(List<PastImport>))]
public sealed partial class ApiJsonContext : JsonSerializerContext;
