using ContractKind = FinanceTracker.Contracts.Notifications.NotificationKind;
using ContractNotification = FinanceTracker.Contracts.Notifications.Notification;
using DomainKind = FinanceTracker.Domain.Notifications.NotificationKind;
using DomainNotification = FinanceTracker.Domain.Notifications.Notification;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// Notifications and their kinds between the domain and the API.
/// </summary>
public static class NotificationMapper
{
    /// <summary>
    /// A notification as the API sends it.
    /// </summary>
    /// <param name="notification">The notification.</param>
    public static ContractNotification ToContract(DomainNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        return new ContractNotification
        {
            Id = notification.Id,
            Kind = ToContract(notification.Kind),
            Title = notification.Title,
            Message = notification.Message,
            Link = notification.Link,
            RaisedAt = notification.Created,
            IsRead = notification.IsRead
        };
    }

    /// <summary>
    /// A kind as the API sends it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static ContractKind ToContract(DomainKind kind) => kind switch
    {
        DomainKind.ConsentEndingSoon => ContractKind.ConsentEndingSoon,
        DomainKind.ConsentEnded => ContractKind.ConsentEnded,
        DomainKind.SyncFailed => ContractKind.SyncFailed,
        DomainKind.BillLate => ContractKind.BillLate,
        DomainKind.BillChanged => ContractKind.BillChanged,
        DomainKind.BillDueSoon => ContractKind.BillDueSoon,
        DomainKind.BudgetNearLimit => ContractKind.BudgetNearLimit,
        DomainKind.BudgetOverLimit => ContractKind.BudgetOverLimit,
        DomainKind.LargeTransaction => ContractKind.LargeTransaction,
        DomainKind.LowBalance => ContractKind.LowBalance,
        DomainKind.SharingInvite => ContractKind.SharingInvite,
        DomainKind.SharingAccepted => ContractKind.SharingAccepted,
        DomainKind.JointAccount => ContractKind.JointAccount,
        DomainKind.SharingChanged => ContractKind.SharingChanged,
        DomainKind.ApiTokenExpiring => ContractKind.ApiTokenExpiring,
        DomainKind.PaydayAllocationReady => ContractKind.PaydayAllocationReady,
        DomainKind.ForecastBelowZero => ContractKind.ForecastBelowZero,
        DomainKind.BudgetGoingOver => ContractKind.BudgetGoingOver,
        DomainKind.YearlyBillRenews => ContractKind.YearlyBillRenews,
        DomainKind.TrialEnds => ContractKind.TrialEnds,
        DomainKind.ContractEnds => ContractKind.ContractEnds,
        DomainKind.MonthlyReview => ContractKind.MonthlyReview,
        DomainKind.YearInReview => ContractKind.YearInReview,
        DomainKind.PossibleDuplicate => ContractKind.PossibleDuplicate,
        DomainKind.BankCharge => ContractKind.BankCharge,
        DomainKind.EndedBillCharged => ContractKind.EndedBillCharged,
        DomainKind.LargeSpendSomewhereNew => ContractKind.LargeSpendSomewhereNew,
        DomainKind.MoneyBackLate => ContractKind.MoneyBackLate,
        DomainKind.MoneyCameBack => ContractKind.MoneyCameBack,
        DomainKind.SettledUp => ContractKind.SettledUp,
        DomainKind.SettleUpPaymentSeen => ContractKind.SettleUpPaymentSeen,
        DomainKind.AssetValueDue => ContractKind.AssetValueDue,
        DomainKind.MortgageDealEnds => ContractKind.MortgageDealEnds,
        DomainKind.ReturnWindowCloses => ContractKind.ReturnWindowCloses,
        DomainKind.WarrantyEnds => ContractKind.WarrantyEnds,
        DomainKind.BackupFailed => ContractKind.BackupFailed,
        DomainKind.RenewalDue => ContractKind.RenewalDue,
        DomainKind.EmergencyPackDue => ContractKind.EmergencyPackDue,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    /// <summary>
    /// A kind as the domain has it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static DomainKind ToDomain(ContractKind kind) => kind switch
    {
        ContractKind.ConsentEndingSoon => DomainKind.ConsentEndingSoon,
        ContractKind.ConsentEnded => DomainKind.ConsentEnded,
        ContractKind.SyncFailed => DomainKind.SyncFailed,
        ContractKind.BillLate => DomainKind.BillLate,
        ContractKind.BillChanged => DomainKind.BillChanged,
        ContractKind.BillDueSoon => DomainKind.BillDueSoon,
        ContractKind.BudgetNearLimit => DomainKind.BudgetNearLimit,
        ContractKind.BudgetOverLimit => DomainKind.BudgetOverLimit,
        ContractKind.LargeTransaction => DomainKind.LargeTransaction,
        ContractKind.LowBalance => DomainKind.LowBalance,
        ContractKind.SharingInvite => DomainKind.SharingInvite,
        ContractKind.SharingAccepted => DomainKind.SharingAccepted,
        ContractKind.JointAccount => DomainKind.JointAccount,
        ContractKind.SharingChanged => DomainKind.SharingChanged,
        ContractKind.ApiTokenExpiring => DomainKind.ApiTokenExpiring,
        ContractKind.PaydayAllocationReady => DomainKind.PaydayAllocationReady,
        ContractKind.ForecastBelowZero => DomainKind.ForecastBelowZero,
        ContractKind.BudgetGoingOver => DomainKind.BudgetGoingOver,
        ContractKind.YearlyBillRenews => DomainKind.YearlyBillRenews,
        ContractKind.TrialEnds => DomainKind.TrialEnds,
        ContractKind.ContractEnds => DomainKind.ContractEnds,
        ContractKind.MonthlyReview => DomainKind.MonthlyReview,
        ContractKind.YearInReview => DomainKind.YearInReview,
        ContractKind.PossibleDuplicate => DomainKind.PossibleDuplicate,
        ContractKind.BankCharge => DomainKind.BankCharge,
        ContractKind.EndedBillCharged => DomainKind.EndedBillCharged,
        ContractKind.LargeSpendSomewhereNew => DomainKind.LargeSpendSomewhereNew,
        ContractKind.MoneyBackLate => DomainKind.MoneyBackLate,
        ContractKind.MoneyCameBack => DomainKind.MoneyCameBack,
        ContractKind.SettledUp => DomainKind.SettledUp,
        ContractKind.SettleUpPaymentSeen => DomainKind.SettleUpPaymentSeen,
        ContractKind.AssetValueDue => DomainKind.AssetValueDue,
        ContractKind.MortgageDealEnds => DomainKind.MortgageDealEnds,
        ContractKind.ReturnWindowCloses => DomainKind.ReturnWindowCloses,
        ContractKind.WarrantyEnds => DomainKind.WarrantyEnds,
        ContractKind.BackupFailed => DomainKind.BackupFailed,
        ContractKind.RenewalDue => DomainKind.RenewalDue,
        ContractKind.EmergencyPackDue => DomainKind.EmergencyPackDue,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}
