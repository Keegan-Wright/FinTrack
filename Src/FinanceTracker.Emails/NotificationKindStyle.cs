using FinanceTracker.Design;
using FinanceTracker.Domain.Notifications;

namespace FinanceTracker.Emails;

/// <summary>
/// How each kind of notification looks in an email. What it's about, in a colour that says how much it matters.
/// </summary>
public static class NotificationKindStyle
{
    /// <summary>
    /// What it's about, a word or two above the title, e.g. <c>Bank access</c>.
    /// </summary>
    /// <param name="kind">The kind of notification.</param>
    public static string Label(NotificationKind kind) => kind switch
    {
        NotificationKind.ConsentEndingSoon => "Bank access",
        NotificationKind.ConsentEnded => "Bank access",
        NotificationKind.SyncFailed => "Syncing",
        NotificationKind.BillLate => "Bills",
        NotificationKind.BillChanged => "Bills",
        NotificationKind.BillDueSoon => "Bills",
        NotificationKind.BudgetNearLimit => "Budgets",
        NotificationKind.BudgetOverLimit => "Budgets",
        NotificationKind.LargeTransaction => "Payments",
        NotificationKind.LowBalance => "Balances",
        NotificationKind.SharingInvite => "Sharing",
        NotificationKind.SharingAccepted => "Sharing",
        NotificationKind.JointAccount => "Sharing",
        NotificationKind.SharingChanged => "Sharing",
        NotificationKind.ApiTokenExpiring => "API tokens",
        NotificationKind.PaydayAllocationReady => "Payday",
        NotificationKind.ForecastBelowZero => "Forecast",
        NotificationKind.BudgetGoingOver => "Budgets",
        NotificationKind.YearlyBillRenews => "Bills",
        NotificationKind.TrialEnds => "Bills",
        NotificationKind.ContractEnds => "Bills",
        NotificationKind.MonthlyReview => "Monthly review",
        NotificationKind.YearInReview => "Year in review",
        NotificationKind.PossibleDuplicate => "Payments",
        NotificationKind.BankCharge => "Payments",
        NotificationKind.EndedBillCharged => "Bills",
        NotificationKind.LargeSpendSomewhereNew => "Payments",
        NotificationKind.MoneyBackLate => "Money owed",
        NotificationKind.MoneyCameBack => "Money owed",
        NotificationKind.SettledUp => "Settle up",
        NotificationKind.SettleUpPaymentSeen => "Settle up",
        NotificationKind.AssetValueDue => "Net worth",
        NotificationKind.MortgageDealEnds => "Debts",
        NotificationKind.ReturnWindowCloses => "Purchases",
        NotificationKind.WarrantyEnds => "Purchases",
        NotificationKind.BackupFailed => "Backups",
        NotificationKind.RenewalDue => "Renewals",
        NotificationKind.EmergencyPackDue => "Your data",
        _ => "Notification"
    };

    /// <summary>
    /// Amber for something to do soon or to keep an eye on, red for something that has gone wrong, the app's green
    /// for news.
    /// </summary>
    /// <param name="kind">The kind of notification.</param>
    public static string Accent(NotificationKind kind) => kind switch
    {
        NotificationKind.ConsentEndingSoon => LightPalette.Warning,
        NotificationKind.ConsentEnded => LightPalette.Error,
        NotificationKind.SyncFailed => LightPalette.Error,
        NotificationKind.BillLate => LightPalette.Error,
        NotificationKind.BillChanged => LightPalette.Warning,
        NotificationKind.BillDueSoon => LightPalette.Primary,
        NotificationKind.BudgetNearLimit => LightPalette.Warning,
        NotificationKind.BudgetOverLimit => LightPalette.Error,
        NotificationKind.LargeTransaction => LightPalette.Primary,
        NotificationKind.LowBalance => LightPalette.Warning,
        NotificationKind.SharingInvite => LightPalette.Primary,
        NotificationKind.SharingAccepted => LightPalette.Primary,
        NotificationKind.JointAccount => LightPalette.Primary,
        NotificationKind.SharingChanged => LightPalette.Primary,
        NotificationKind.ApiTokenExpiring => LightPalette.Warning,
        NotificationKind.PaydayAllocationReady => LightPalette.Primary,
        NotificationKind.ForecastBelowZero => LightPalette.Warning,
        NotificationKind.BudgetGoingOver => LightPalette.Warning,
        NotificationKind.YearlyBillRenews => LightPalette.Primary,
        NotificationKind.TrialEnds => LightPalette.Warning,
        NotificationKind.ContractEnds => LightPalette.Primary,
        NotificationKind.MonthlyReview => LightPalette.Primary,
        NotificationKind.YearInReview => LightPalette.Primary,
        NotificationKind.PossibleDuplicate => LightPalette.Warning,
        NotificationKind.BankCharge => LightPalette.Warning,
        NotificationKind.EndedBillCharged => LightPalette.Error,
        NotificationKind.LargeSpendSomewhereNew => LightPalette.Warning,
        NotificationKind.MoneyBackLate => LightPalette.Warning,
        NotificationKind.MoneyCameBack => LightPalette.Success,
        NotificationKind.SettledUp => LightPalette.Success,
        NotificationKind.SettleUpPaymentSeen => LightPalette.Primary,
        NotificationKind.AssetValueDue => LightPalette.Primary,
        NotificationKind.MortgageDealEnds => LightPalette.Primary,
        NotificationKind.ReturnWindowCloses => LightPalette.Warning,
        NotificationKind.WarrantyEnds => LightPalette.Primary,
        NotificationKind.BackupFailed => LightPalette.Error,
        NotificationKind.RenewalDue => LightPalette.Warning,
        NotificationKind.EmergencyPackDue => LightPalette.Primary,
        _ => LightPalette.Primary
    };
}
