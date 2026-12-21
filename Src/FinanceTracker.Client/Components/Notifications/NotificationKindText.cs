using FinanceTracker.Contracts.Notifications;
using MudBlazor;

namespace FinanceTracker.Client.Components.Notifications;

/// <summary>
/// How each kind of notification reads and looks the icon beside it.
/// </summary>
public static class NotificationKindText
{
    /// <summary>
    /// Every kind, in the order the settings list them.
    /// </summary>
    public static IReadOnlyList<NotificationKind> All { get; } = Enum.GetValues<NotificationKind>();

    /// <summary>
    /// Whether only admins are sent the kind, so only they see it in the settings.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static bool IsAdminOnly(NotificationKind kind) => kind == NotificationKind.BackupFailed;

    /// <summary>
    /// What the kind is about, as the settings put it, e.g. <c>A bank's access ending soon</c>.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string Label(NotificationKind kind) => kind switch
    {
        NotificationKind.ConsentEndingSoon => "A bank's access ending soon",
        NotificationKind.ConsentEnded => "A bank's access having ended",
        NotificationKind.SyncFailed => "A bank failing to sync",
        NotificationKind.BillLate => "A bill going unpaid",
        NotificationKind.BillChanged => "A bill costing a different amount",
        NotificationKind.BillDueSoon => "A bill coming up",
        NotificationKind.BudgetNearLimit => "A budget nearing its limit",
        NotificationKind.BudgetOverLimit => "A budget going over",
        NotificationKind.LargeTransaction => "A large payment",
        NotificationKind.LowBalance => "An account running low",
        NotificationKind.SharingInvite => "Someone inviting you to share",
        NotificationKind.SharingAccepted => "Someone accepting your invite to share",
        NotificationKind.JointAccount => "A joint account being merged or split",
        NotificationKind.SharingChanged => "Someone changing what they share with you",
        NotificationKind.ApiTokenExpiring => "An API token expiring",
        NotificationKind.PaydayAllocationReady => "Payday money arriving, with allocation lines to move",
        NotificationKind.ForecastBelowZero => "Your balance forecast to go below zero before payday",
        NotificationKind.BudgetGoingOver => "A budget on pace to go over",
        NotificationKind.YearlyBillRenews => "A yearly bill renewing in 2 weeks",
        NotificationKind.TrialEnds => "A free trial ending in 2 days",
        NotificationKind.ContractEnds => "A contract ending in 5 weeks",
        NotificationKind.MonthlyReview => "Your monthly review, once a month ends",
        NotificationKind.YearInReview => "Your year in review, once a year ends",
        NotificationKind.PossibleDuplicate => "A payment that may have been charged twice",
        NotificationKind.BankCharge => "Your bank charging a fee or interest",
        NotificationKind.EndedBillCharged => "A bill you ended charging again",
        NotificationKind.LargeSpendSomewhereNew => "A large payment somewhere you have not paid before",
        NotificationKind.MoneyBackLate => "Money you expect back not seen by its day",
        NotificationKind.MoneyCameBack => "Money you expect back coming in",
        NotificationKind.SettledUp => "Someone settling up with you",
        NotificationKind.SettleUpPaymentSeen => "A payment that may settle up with someone",
        NotificationKind.AssetValueDue => "An asset due a new value",
        NotificationKind.MortgageDealEnds => "A mortgage deal ending in 3 months",
        NotificationKind.ReturnWindowCloses => "The last day to return something in 3 days",
        NotificationKind.WarrantyEnds => "A warranty ending in a month",
        NotificationKind.BackupFailed => "Backups needing attention",
        NotificationKind.RenewalDue => "Something due for renewal",
        NotificationKind.EmergencyPackDue => "Time to update your emergency pack",
        _ => kind.ToString()
    };

    /// <summary>
    /// The icon a kind of notification is shown with.
    /// </summary>
    /// <param name="kind">The kind of notification.</param>
    public static string Icon(NotificationKind kind) => kind switch
    {
        NotificationKind.ConsentEndingSoon => Icons.Material.Outlined.HourglassBottom,
        NotificationKind.ConsentEnded => Icons.Material.Outlined.LinkOff,
        NotificationKind.SyncFailed => Icons.Material.Outlined.SyncProblem,
        NotificationKind.BillLate => Icons.Material.Outlined.EventBusy,
        NotificationKind.BillChanged => Icons.Material.Outlined.PriceChange,
        NotificationKind.BillDueSoon => Icons.Material.Outlined.Event,
        NotificationKind.BudgetNearLimit => Icons.Material.Outlined.DataUsage,
        NotificationKind.BudgetOverLimit => Icons.Material.Outlined.MoneyOff,
        NotificationKind.LargeTransaction => Icons.Material.Outlined.Payments,
        NotificationKind.LowBalance => Icons.Material.Outlined.AccountBalanceWallet,
        NotificationKind.SharingInvite => Icons.Material.Outlined.GroupAdd,
        NotificationKind.SharingAccepted => Icons.Material.Outlined.Handshake,
        NotificationKind.JointAccount => Icons.Material.Outlined.JoinInner,
        NotificationKind.SharingChanged => Icons.Material.Outlined.Share,
        NotificationKind.ApiTokenExpiring => Icons.Material.Outlined.Key,
        NotificationKind.PaydayAllocationReady => Icons.Material.Outlined.CallSplit,
        NotificationKind.ForecastBelowZero => Icons.Material.Outlined.TrendingDown,
        NotificationKind.BudgetGoingOver => Icons.Material.Outlined.Speed,
        NotificationKind.YearlyBillRenews => Icons.Material.Outlined.EventRepeat,
        NotificationKind.TrialEnds => Icons.Material.Outlined.HourglassBottom,
        NotificationKind.ContractEnds => Icons.Material.Outlined.Handshake,
        NotificationKind.MonthlyReview => Icons.Material.Outlined.EventNote,
        NotificationKind.YearInReview => Icons.Material.Outlined.EventNote,
        NotificationKind.PossibleDuplicate => Icons.Material.Outlined.ContentCopy,
        NotificationKind.BankCharge => Icons.Material.Outlined.AccountBalance,
        NotificationKind.EndedBillCharged => Icons.Material.Outlined.EventBusy,
        NotificationKind.LargeSpendSomewhereNew => Icons.Material.Outlined.NewReleases,
        NotificationKind.MoneyBackLate => Icons.Material.Outlined.CurrencyExchange,
        NotificationKind.MoneyCameBack => Icons.Material.Outlined.Savings,
        NotificationKind.SettledUp => Icons.Material.Outlined.Handshake,
        NotificationKind.SettleUpPaymentSeen => Icons.Material.Outlined.Handshake,
        NotificationKind.AssetValueDue => Icons.Material.Outlined.Update,
        NotificationKind.MortgageDealEnds => Icons.Material.Outlined.House,
        NotificationKind.ReturnWindowCloses => Icons.Material.Outlined.AssignmentReturn,
        NotificationKind.WarrantyEnds => Icons.Material.Outlined.VerifiedUser,
        NotificationKind.BackupFailed => Icons.Material.Outlined.Backup,
        NotificationKind.RenewalDue => Icons.Material.Outlined.Autorenew,
        NotificationKind.EmergencyPackDue => Icons.Material.Outlined.FolderShared,
        _ => Icons.Material.Outlined.Notifications
    };
}
