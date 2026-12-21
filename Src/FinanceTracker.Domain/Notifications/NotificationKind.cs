namespace FinanceTracker.Domain.Notifications;

/// <summary>
/// What a <see cref="Notification"/> is about, which also decides whether the user has it emailed, see
/// <see cref="NotificationSettings"/>.
/// </summary>
public enum NotificationKind
{
    /// <summary>
    /// A bank connection's consent ends within a week, or by tomorrow.
    /// </summary>
    ConsentEndingSoon = 0,

    /// <summary>
    /// A bank connection's consent has ended, so it no longer syncs until it's renewed.
    /// </summary>
    ConsentEnded = 1,

    /// <summary>
    /// A bank connection failed to sync, said once until it syncs again.
    /// </summary>
    SyncFailed = 2,

    /// <summary>
    /// A bill went unpaid past its due date, said once for each due date.
    /// </summary>
    BillLate = 3,

    /// <summary>
    /// A bill was paid a different amount than expected, e.g. its price went up, said once for each due date.
    /// </summary>
    BillChanged = 4,

    /// <summary>
    /// A bill is due within the days the user asked to be reminded, saying when the balance won't cover it.
    /// </summary>
    BillDueSoon = 5,

    /// <summary>
    /// A budget's spending this month reached the percentage of it the user asked to be warned at.
    /// </summary>
    BudgetNearLimit = 6,

    /// <summary>
    /// A budget's spending this month went over what it has.
    /// </summary>
    BudgetOverLimit = 7,

    /// <summary>
    /// Money went out over the amount the user asked to hear about.
    /// </summary>
    LargeTransaction = 8,

    /// <summary>
    /// An account's balance, less money still pending out, went below the amount the user set for it. For a card, the
    /// credit left.
    /// </summary>
    LowBalance = 9,

    /// <summary>
    /// Another user invited them to share.
    /// </summary>
    SharingInvite = 10,

    /// <summary>
    /// Someone they invited to share accepted.
    /// </summary>
    SharingAccepted = 11,

    /// <summary>
    /// The other person merged a joint account they both connected, or split it again.
    /// </summary>
    JointAccount = 12,

    /// <summary>
    /// Someone they're linked with changed what they share with them, declined their invite, or ended the link.
    /// </summary>
    SharingChanged = 13,

    /// <summary>
    /// One of their API tokens expires within a week, or has expired, so whatever uses it stops working.
    /// </summary>
    ApiTokenExpiring = 14,

    /// <summary>
    /// Payday's money has arrived and their payday allocation has lines to move, said once each payday.
    /// </summary>
    PaydayAllocationReady = 15,

    /// <summary>
    /// Their cash flow forecast goes below nothing before payday, said once each time it goes below.
    /// </summary>
    ForecastBelowZero = 16,

    /// <summary>
    /// A budget's spending this month is on pace to go over what it has, said once a month a few days in.
    /// </summary>
    BudgetGoingOver = 17,

    /// <summary>
    /// A yearly bill renews soon, a couple of weeks ahead, to check the price or shop around first.
    /// </summary>
    YearlyBillRenews = 18,

    /// <summary>
    /// A bill's free trial ends in a couple of days, to cancel before it starts costing.
    /// </summary>
    TrialEnds = 19,

    /// <summary>
    /// A bill's contract or deal ends in a few weeks, to shop around before it rolls onto a worse rate.
    /// </summary>
    ContractEnds = 20,

    /// <summary>
    /// The review of a pay period or month just ended, sent once the first sync after it has brought in its last day.
    /// Off until the user turns it on.
    /// </summary>
    MonthlyReview = 21,

    /// <summary>
    /// The review of a calendar or tax year just ended. Off until the user turns it on.
    /// </summary>
    YearInReview = 22,

    /// <summary>
    /// Two payments with the same amount and description on one account within 2 days, which may be one charged twice.
    /// Said once for each pair.
    /// </summary>
    PossibleDuplicate = 23,

    /// <summary>
    /// The bank charged a fee or interest, e.g. for going overdrawn. Said once for each charge.
    /// </summary>
    BankCharge = 24,

    /// <summary>
    /// A bill the user ended was paid again after it ended, e.g. a cancelled subscription still charging. Said once for
    /// each payment.
    /// </summary>
    EndedBillCharged = 25,

    /// <summary>
    /// Money went out over the large payment amount at a place the user has never paid before, said in place of
    /// <see cref="LargeTransaction"/> for that payment.
    /// </summary>
    LargeSpendSomewhereNew = 26,

    /// <summary>
    /// Money the user expected back for a payment hasn't come in by the day they said, said once for each.
    /// </summary>
    MoneyBackLate = 27,

    /// <summary>
    /// Money the user expected back for a payment came in, said once for each.
    /// </summary>
    MoneyCameBack = 28,

    /// <summary>
    /// A payment from a household member was exactly what they owed, so it settled up on its own. Said once for each.
    /// </summary>
    SettledUp = 29,

    /// <summary>
    /// A payment to or from a household member may settle up some of what's owed, for the user to say. Said once
    /// for each.
    /// </summary>
    SettleUpPaymentSeen = 30,

    /// <summary>
    /// An asset's value hasn't been updated for as long as the user asked to be reminded after. Said once for each
    /// value.
    /// </summary>
    AssetValueDue = 31,

    /// <summary>
    /// A mortgage's deal ends in about 3 months, time to look at new deals before it moves onto the lender's standard
    /// rate. Said once for each deal end.
    /// </summary>
    MortgageDealEnds = 32,

    /// <summary>
    /// The last day to return something bought is a few days off, to take it back first if it isn't being kept. Said
    /// once for each return by date.
    /// </summary>
    ReturnWindowCloses = 33,

    /// <summary>
    /// Something bought comes out of warranty in about a month, to check it still works while it's covered. Said once
    /// for each warranty end.
    /// </summary>
    WarrantyEnds = 34,

    /// <summary>
    /// A scheduled backup failed, or the weekly check found the newest backup couldn't be restored from. Only for
    /// admins, and said once until a check passes again.
    /// </summary>
    BackupFailed = 35,

    /// <summary>
    /// Something with a date to renew by, e.g. car insurance or a passport, is due soon, as many days ahead as the
    /// user chose for it. Said once for each date it's due.
    /// </summary>
    RenewalDue = 36,

    /// <summary>
    /// It's 6 months since the user made their "if something happens to me" pack, time to make it again so it's up
    /// to date. Only once they've made one. Never says what's in it.
    /// </summary>
    EmergencyPackDue = 37
}
