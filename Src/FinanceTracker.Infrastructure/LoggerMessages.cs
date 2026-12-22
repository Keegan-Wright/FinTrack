using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Connections;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// Source generated log messages for the infrastructure, see <c>FinanceTracker.WebLoggerMessages</c> for the web
/// app's and <see cref="ChangeLoggerMessages"/> for what users change.
/// </summary>
/// <remarks>
/// The methods take the logger as a <c>this</c> parameter rather than sitting in an <c>extension</c> block, as the
/// logging source generator only recognises the classic form.
/// </remarks>
public static partial class LoggerMessages
{
    /// <summary>
    /// Logs at error: <c>Error occurred syncing standing orders for provider {providerId} with account {accountId} for
    /// user {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="providerId">The bank connection.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Error,
        "Error occurred syncing standing orders for provider {providerId} with account {accountId} for user {userId}")]
    public static partial void LogErrorSyncingStandingOrders(this ILogger logger, Exception exception, Guid providerId,
        string accountId, Guid userId);

    /// <summary>
    /// Logs at error: <c>Error occurred syncing direct debits for provider {providerId} with account {accountId} for
    /// user {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="providerId">The bank connection.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Error,
        "Error occurred syncing direct debits for provider {providerId} with account {accountId} for user {userId}")]
    public static partial void LogErrorSyncingDirectDebits(this ILogger logger, Exception exception, Guid providerId,
        string accountId, Guid userId);

    /// <summary>
    /// Logs at error: <c>Error occurred syncing the account balance for provider {providerId} with account {accountId}
    /// for user {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="providerId">The bank connection.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Error,
        "Error occurred syncing the account balance for provider {providerId} with account {accountId} for user " +
        "{userId}")]
    public static partial void LogErrorSyncingAccountBalance(this ILogger logger, Exception exception, Guid providerId,
        string accountId, Guid userId);

    /// <summary>
    /// Logs at error: <c>Error occurred syncing transactions for provider {providerId} with account {accountId} for
    /// user {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="providerId">The bank connection.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Error,
        "Error occurred syncing transactions for provider {providerId} with account {accountId} for user {userId}")]
    public static partial void LogErrorSyncingTransactions(this ILogger logger, Exception exception, Guid providerId,
        string accountId, Guid userId);

    /// <summary>
    /// Logs at error: <c>Error occurred syncing pending transactions for provider {providerId} with account {accountId}
    /// for user {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="providerId">The bank connection.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Error,
        "Error occurred syncing pending transactions for provider {providerId} with account {accountId} for user " +
        "{userId}")]
    public static partial void LogErrorSyncingPendingTransactions(this ILogger logger, Exception exception,
        Guid providerId, string accountId, Guid userId);

    /// <summary>
    /// Logs at error: <c>The browser hit an error for user {userId} on {page}, logged by {category}: {exceptionType}:
    /// {errorMessage}\n{stackTrace}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="page">The page it happened on.</param>
    /// <param name="category">The logger's category.</param>
    /// <param name="exceptionType">The exception's type.</param>
    /// <param name="errorMessage">The error's message.</param>
    /// <param name="stackTrace">The stack trace.</param>
    [LoggerMessage(LogLevel.Error,
        "The browser hit an error for user {userId} on {page}, logged by {category}: {exceptionType}: " +
        "{errorMessage}\n{stackTrace}")]
    public static partial void LogBrowserError(this ILogger logger, Guid userId, string page, string category,
        string? exceptionType, string errorMessage, string? stackTrace);

    /// <summary>
    /// Logs at information: <c>Synced connection {connectionId} for user {userId} in {elapsedMs}ms: {accounts}
    /// accounts, {cards} cards, {added} transactions added, {updated} updated, {pendingRemoved} stale pending removed,
    /// {failedFetches} fetches failed</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionId">The bank connection.</param>
    /// <param name="userId">The user.</param>
    /// <param name="accounts">How many accounts.</param>
    /// <param name="cards">How many cards.</param>
    /// <param name="added">How many were added.</param>
    /// <param name="updated">How many were updated.</param>
    /// <param name="pendingRemoved">How many pending transactions were removed.</param>
    /// <param name="failedFetches">How many fetches failed.</param>
    /// <param name="elapsedMs">How long it took, in milliseconds.</param>
    [LoggerMessage(LogLevel.Information,
        "Synced connection {connectionId} for user {userId} in {elapsedMs}ms: {accounts} accounts, {cards} cards, " +
        "{added} transactions added, {updated} updated, {pendingRemoved} stale pending removed, {failedFetches} " +
        "fetches failed")]
    public static partial void LogSyncedConnection(this ILogger logger, Guid connectionId, Guid userId, int accounts,
        int cards, int added, int updated, int pendingRemoved, int failedFetches, long elapsedMs);

    /// <summary>
    /// Logs at information: <c>Removed {count} stale pending transactions from account {accountId} for user
    /// {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="count">How many.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Information,
        "Removed {count} stale pending transactions from account {accountId} for user {userId}")]
    public static partial void LogRemovedStalePendingTransactions(this ILogger logger, int count, Guid accountId,
        Guid userId);

    /// <summary>
    /// Logs at information: <c>Matched transfers for user {userId} over {considered} transactions: {transfers}
    /// transfers, {toReview} to review, {cleared} cleared</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="considered">How many were looked at.</param>
    /// <param name="transfers">How many were decided to be transfers.</param>
    /// <param name="toReview">How many were put up for review.</param>
    /// <param name="cleared">How many were cleared of an earlier decision.</param>
    [LoggerMessage(LogLevel.Information,
        "Matched transfers for user {userId} over {considered} transactions: {transfers} transfers, {toReview} to " +
        "review, {cleared} cleared")]
    public static partial void LogMatchedTransfers(this ILogger logger, Guid userId, int considered, int transfers,
        int toReview, int cleared);

    /// <summary>
    /// Logs at debug: <c>No transactions changed for user {userId} since transfers were last matched</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Debug, "No transactions changed for user {userId} since transfers were last matched")]
    public static partial void LogNoTransferChanges(this ILogger logger, Guid userId);

    /// <summary>
    /// Logs at warning: <c>TrueLayer refused the {requested} request with {statusCode} {reasonPhrase}, tl-trace-id
    /// {traceId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="requested">What was asked for.</param>
    /// <param name="statusCode">The status the provider answered with.</param>
    /// <param name="reasonPhrase">The provider's reason, null when it gave none.</param>
    /// <param name="traceId">The provider's trace id.</param>
    [LoggerMessage(LogLevel.Warning,
        "TrueLayer refused the {requested} request with {statusCode} {reasonPhrase}, tl-trace-id {traceId}")]
    public static partial void LogTrueLayerRequestRefused(this ILogger logger, string requested, int statusCode,
        string? reasonPhrase, string traceId);

    /// <summary>
    /// Logs at warning: <c>Connection {connectionId} for user {userId} has no active consent, re-authentication is
    /// required before it can sync</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionId">The bank connection.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning,
        "Connection {connectionId} for user {userId} has no active consent, re-authentication is required before it " +
        "can sync")]
    public static partial void LogConnectionNotAuthenticated(this ILogger logger, Guid connectionId, Guid userId);

    /// <summary>
    /// Logs at information: <c>Connection {connectionId} for user {userId} now syncs through {aggregator}, the
    /// consent it synced through can't</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionId">The bank connection.</param>
    /// <param name="userId">The user.</param>
    /// <param name="aggregator">The aggregator it syncs through now.</param>
    [LoggerMessage(LogLevel.Information,
        "Connection {connectionId} for user {userId} now syncs through {aggregator}, the consent it synced through " +
        "can't")]
    public static partial void LogSyncingThroughAnotherAggregator(this ILogger logger, Guid connectionId,
        Guid userId, BankAggregator aggregator);

    /// <summary>
    /// Logs at warning: <c>Left out {aggregator}'s banks, it couldn't be reached</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">Why it couldn't.</param>
    /// <param name="aggregator">The aggregator.</param>
    [LoggerMessage(LogLevel.Warning, "Left out {aggregator}'s banks, it couldn't be reached")]
    public static partial void LogAggregatorBanksUnavailable(this ILogger logger, Exception exception,
        BankAggregator aggregator);

    /// <summary>
    /// Logs at debug: <c>Left out standing orders and direct debits for connection {connectionId} for user {userId},
    /// the bank only releases them just after the user authenticates, last at {consentGrantedAt}. The stored ones are
    /// kept until the next renewal</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionId">The bank connection.</param>
    /// <param name="userId">The user.</param>
    /// <param name="consentGrantedAt">When the user last consented.</param>
    [LoggerMessage(LogLevel.Debug,
        "Left out standing orders and direct debits for connection {connectionId} for user {userId}, the bank only " +
        "releases them just after the user authenticates, last at {consentGrantedAt}. The stored ones are kept until " +
        "the next renewal")]
    public static partial void LogStandingOrdersAndDirectDebitsSkipped(this ILogger logger, Guid connectionId,
        Guid userId, DateTime consentGrantedAt);

    /// <summary>
    /// Logs at information: <c>Updated {refreshed} balance snapshots for {day} for user {userId}, {stale} of the day's
    /// snapshots are stale</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="day">The day.</param>
    /// <param name="refreshed">How many were refreshed.</param>
    /// <param name="stale">How many are stale.</param>
    [LoggerMessage(LogLevel.Information,
        "Updated {refreshed} balance snapshots for {day} for user {userId}, {stale} of the day's snapshots are stale")]
    public static partial void LogSnapshotBalances(this ILogger logger, Guid userId, DateOnly day, int refreshed,
        int stale);

    /// <summary>
    /// Logs at information: <c>Worked out {days} past closing balances across {accounts} accounts for user
    /// {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="accounts">How many accounts.</param>
    /// <param name="days">How many days.</param>
    [LoggerMessage(LogLevel.Information,
        "Worked out {days} past closing balances across {accounts} accounts for user {userId}")]
    public static partial void LogBackfilledBalanceHistory(this ILogger logger, Guid userId, int accounts, int days);

    /// <summary>
    /// Logs at debug: <c>No account has a balance to snapshot for {day} for user {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="day">The day.</param>
    [LoggerMessage(LogLevel.Debug, "No account has a balance to snapshot for {day} for user {userId}")]
    public static partial void LogNoBalancesToSnapshot(this ILogger logger, Guid userId, DateOnly day);

    /// <summary>
    /// Logs at information: <c>Applied {rules} rules for user {userId} to {considered} transactions, {changed}
    /// changed</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="rules">How many rules.</param>
    /// <param name="considered">How many were looked at.</param>
    /// <param name="changed">How many changed.</param>
    [LoggerMessage(LogLevel.Information,
        "Applied {rules} rules for user {userId} to {considered} transactions, {changed} changed")]
    public static partial void LogAppliedRules(this ILogger logger, Guid userId, int rules, int considered,
        int changed);

    /// <summary>
    /// Logs at debug: <c>Rule {ruleId} matched {matched} transactions for user {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="ruleId">The rule.</param>
    /// <param name="matched">How many matched.</param>
    [LoggerMessage(LogLevel.Debug, "Rule {ruleId} matched {matched} transactions for user {userId}")]
    public static partial void LogRuleMatched(this ILogger logger, Guid userId, Guid ruleId, int matched);

    /// <summary>
    /// Logs at information: <c>Re-applied rules to the {considered} transactions rule {ruleId} reached for user
    /// {userId}, {changed} changed</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="ruleId">The rule.</param>
    /// <param name="considered">How many were looked at.</param>
    /// <param name="changed">How many changed.</param>
    [LoggerMessage(LogLevel.Information,
        "Re-applied rules to the {considered} transactions rule {ruleId} reached for user {userId}, {changed} changed")]
    public static partial void LogReappliedRules(this ILogger logger, Guid userId, Guid ruleId, int considered,
        int changed);

    /// <summary>
    /// Logs at information: <c>Applied rule {ruleId} to the {reached} existing transactions it reaches for user
    /// {userId}, {changed} changed</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="ruleId">The rule.</param>
    /// <param name="reached">How many the rules reached.</param>
    /// <param name="changed">How many changed.</param>
    [LoggerMessage(LogLevel.Information,
        "Applied rule {ruleId} to the {reached} existing transactions it reaches for user {userId}, {changed} changed")]
    public static partial void LogAppliedRuleToExisting(this ILogger logger, Guid userId, Guid ruleId, int reached,
        int changed);

    /// <summary>
    /// Logs at information: <c>Synced bills for user {userId}, {added} added, {ended} ended, {matched} transactions
    /// matched, {pricesChanged} prices changed, {suggested} subscriptions suggested</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="added">How many were added.</param>
    /// <param name="ended">How many ended.</param>
    /// <param name="matched">How many matched.</param>
    /// <param name="pricesChanged">How many changed price.</param>
    /// <param name="suggested">How many were suggested.</param>
    [LoggerMessage(LogLevel.Information,
        "Synced bills for user {userId}, {added} added, {ended} ended, {matched} transactions matched, " +
        "{pricesChanged} prices changed, {suggested} subscriptions suggested")]
    public static partial void LogSyncedBills(this ILogger logger, Guid userId, int added, int ended, int matched,
        int pricesChanged, int suggested);

    /// <summary>
    /// Logs at information: <c>Synced pay for user {userId}, {incomes} incomes like pay found, {payDays} pay days
    /// known, chosen {chosen}, off {off}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="incomes">How many incomes were found.</param>
    /// <param name="payDays">How many pay days.</param>
    /// <param name="chosen">Whether the user chose the pay.</param>
    /// <param name="off">Whether pay periods are off.</param>
    [LoggerMessage(LogLevel.Information,
        "Synced pay for user {userId}, {incomes} incomes like pay found, {payDays} pay days known, chosen {chosen}, " +
        "off {off}")]
    public static partial void LogSyncedPay(this ILogger logger, Guid userId, int incomes, int payDays, bool chosen,
        bool off);

    /// <summary>
    /// Logs at information: <c>Deleted debt {debtId} for user {userId}, {payments} payments and {rules} rules no longer
    /// pay it off</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="debtId">The debt.</param>
    /// <param name="payments">How many payments.</param>
    /// <param name="rules">How many rules.</param>
    [LoggerMessage(LogLevel.Information,
        "Deleted debt {debtId} for user {userId}, {payments} payments and {rules} rules no longer pay it off")]
    public static partial void LogDeletedDebt(this ILogger logger, Guid userId, Guid debtId, int payments, int rules);

    /// <summary>
    /// Logs at information: <c>Deleted asset {assetId} for user {userId}, {payments} payments and {rules} rules no
    /// longer pay into it</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="assetId">The asset.</param>
    /// <param name="payments">How many payments.</param>
    /// <param name="rules">How many rules.</param>
    [LoggerMessage(LogLevel.Information,
        "Deleted asset {assetId} for user {userId}, {payments} payments and {rules} rules no longer pay into it")]
    public static partial void LogDeletedAsset(this ILogger logger, Guid userId, Guid assetId, int payments,
        int rules);

    /// <summary>
    /// Logs at information: <c>Notified user {userId} of {kind} with notification {notificationId}: in app {inApp},
    /// emailed {emailed}, webhook {webhook}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="kind">What it's about.</param>
    /// <param name="notificationId">The notification.</param>
    /// <param name="inApp">Whether it shows in the app.</param>
    /// <param name="emailed">Whether it's emailed.</param>
    /// <param name="webhook">Whether it's posted to the webhook.</param>
    /// <param name="pushed">Whether it's pushed to their devices.</param>
    [LoggerMessage(LogLevel.Information,
        "Notified user {userId} of {kind} with notification {notificationId}: in app {inApp}, emailed {emailed}, " +
        "webhook {webhook}, pushed {pushed}")]
    public static partial void LogNotified(this ILogger logger, Guid userId, NotificationKind kind, Guid notificationId,
        bool inApp, bool emailed, bool webhook, bool pushed);

    /// <summary>
    /// Logs at warning: <c>Connection {connectionId} for user {userId} has started failing to sync, they've been
    /// told</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionId">The bank connection.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning,
        "Connection {connectionId} for user {userId} has started failing to sync, they've been told")]
    public static partial void LogConnectionSyncFailing(this ILogger logger, Guid connectionId, Guid userId);

    /// <summary>
    /// Logs at information: <c>Connection {connectionId} for user {userId} syncs again, it had been failing since
    /// {failingSince}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionId">The bank connection.</param>
    /// <param name="userId">The user.</param>
    /// <param name="failingSince">When it started failing.</param>
    [LoggerMessage(LogLevel.Information,
        "Connection {connectionId} for user {userId} syncs again, it had been failing since {failingSince}")]
    public static partial void LogConnectionSyncRecovered(this ILogger logger, Guid connectionId, Guid userId,
        DateTime failingSince);

    /// <summary>
    /// Logs at warning: <c>Couldn't email notification {notificationId} to user {userId}, it still shows in the
    /// app</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="notificationId">The notification.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning,
        "Couldn't email notification {notificationId} to user {userId}, it still shows in the app")]
    public static partial void LogNotificationEmailFailed(this ILogger logger, Exception exception, Guid notificationId,
        Guid userId);

    /// <summary>
    /// Logs at warning: <c>Couldn't post notification {notificationId} to user {userId}'s webhook, it still shows in
    /// the app</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="notificationId">The notification.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning,
        "Couldn't post notification {notificationId} to user {userId}'s webhook, it still shows in the app")]
    public static partial void LogNotificationWebhookFailed(this ILogger logger, Exception exception,
        Guid notificationId, Guid userId);

    /// <summary>
    /// Logs at warning: <c>Couldn't post user {userId} their test webhook</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning, "Couldn't post user {userId} their test webhook")]
    public static partial void LogTestWebhookFailed(this ILogger logger, Exception exception, Guid userId);

    /// <summary>
    /// Logs at warning: <c>Couldn't send user {userId} their test email</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning, "Couldn't send user {userId} their test email")]
    public static partial void LogTestEmailFailed(this ILogger logger, Exception exception, Guid userId);

    /// <summary>
    /// Logs at warning: <c>Couldn't record how notification {notificationId} was sent for user {userId}, their settings
    /// were saved by something else at the same moment</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="notificationId">The notification.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning,
        "Couldn't record how notification {notificationId} was sent for user {userId}, their settings were saved by " +
        "something else at the same moment")]
    public static partial void LogNotificationDeliveryNotRecorded(this ILogger logger, Exception exception,
        Guid notificationId, Guid userId);

    /// <summary>
    /// Logs at warning <c>Couldn't push user {userId} their test to device {deviceId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="userId">The user.</param>
    /// <param name="deviceId">The device.</param>
    [LoggerMessage(LogLevel.Warning, "Couldn't push user {userId} their test to device {deviceId}")]
    public static partial void LogTestPushFailed(this ILogger logger, Exception exception, Guid userId,
        Guid deviceId);

    /// <summary>
    /// Logs at warning <c>Couldn't push notification {notificationId} to user {userId}'s device {deviceId}, it still
    /// shows in the app</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="notificationId">The notification.</param>
    /// <param name="userId">The user.</param>
    /// <param name="deviceId">The device.</param>
    [LoggerMessage(LogLevel.Warning,
        "Couldn't push notification {notificationId} to user {userId}'s device {deviceId}, it still shows in the app")]
    public static partial void LogNotificationPushFailed(this ILogger logger, Exception exception,
        Guid notificationId, Guid userId, Guid deviceId);

    /// <summary>
    /// Logs at information <c>Removed user {userId}'s push device {deviceId}, its browser has unsubscribed</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="deviceId">The device.</param>
    [LoggerMessage(LogLevel.Information,
        "Removed user {userId}'s push device {deviceId}, its browser has unsubscribed")]
    public static partial void LogPushDeviceGone(this ILogger logger, Guid userId, Guid deviceId);

    /// <summary>
    /// Logs at information <c>Moved push device {deviceId} from user {previousUserId} to user {userId}, the browser
    /// changed hands</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="deviceId">The device the last user had.</param>
    /// <param name="previousUserId">Who had it.</param>
    /// <param name="userId">Who has it now.</param>
    [LoggerMessage(LogLevel.Information,
        "Moved push device {deviceId} from user {previousUserId} to user {userId}, the browser changed hands")]
    public static partial void LogPushDeviceChangedHands(this ILogger logger, Guid deviceId, Guid previousUserId,
        Guid userId);

    /// <summary>
    /// Logs at information <c>Re-encrypted {count} document files with encryption key {keyId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="count">How many.</param>
    /// <param name="keyId">The key's id.</param>
    [LoggerMessage(LogLevel.Information, "Re-encrypted {count} document files with encryption key {keyId}")]
    public static partial void LogDocumentFilesReencrypted(this ILogger logger, int count, int keyId);

    /// <summary>
    /// Logs at warning <c>Removed job {job}, this build has no {jobType}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="job">The job's name.</param>
    /// <param name="jobType">The class it was stored with.</param>
    [LoggerMessage(LogLevel.Warning, "Removed job {job}, this build has no {jobType}")]
    public static partial void LogUnloadableJobRemoved(this ILogger logger, string job, string jobType);

    /// <summary>
    /// Logs at information <c>Re-encrypted the backup password with backup key {keyId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="keyId">The key's id.</param>
    [LoggerMessage(LogLevel.Information, "Re-encrypted the backup password with backup key {keyId}")]
    public static partial void LogBackupPasswordReencrypted(this ILogger logger, int keyId);

    /// <summary>
    /// Logs at error <c>The saved backup settings don't match their integrity tag, so the backup password wasn't
    /// re-encrypted</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    [LoggerMessage(LogLevel.Error,
        "The saved backup settings don't match their integrity tag, so the backup password wasn't re-encrypted")]
    public static partial void LogBackupSettingsTampered(this ILogger logger);

    /// <summary>
    /// Logs at information <c>Made backup {name}, {size} bytes, and removed {removed} older ones</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="name">The backup's file name.</param>
    /// <param name="size">Its size in bytes.</param>
    /// <param name="removed">How many older backups were removed.</param>
    [LoggerMessage(LogLevel.Information, "Made backup {name}, {size} bytes, and removed {removed} older ones")]
    public static partial void LogBackupMade(this ILogger logger, string name, long size, int removed);

    /// <summary>
    /// Logs at warning <c>Removed {count} unfinished backups left by a run that didn't finish</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="count">How many.</param>
    [LoggerMessage(LogLevel.Warning, "Removed {count} unfinished backups left by a run that didn't finish")]
    public static partial void LogUnfinishedBackupsRemoved(this ILogger logger, int count);

    /// <summary>
    /// Logs at information <c>Checked backup {name}, {items} items in its dump and {documents} documents</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="name">The backup's file name.</param>
    /// <param name="items">How many items pg_restore listed in its dump.</param>
    /// <param name="documents">How many documents it holds.</param>
    [LoggerMessage(LogLevel.Information,
        "Checked backup {name}, {items} items in its dump and {documents} documents")]
    public static partial void LogBackupChecked(this ILogger logger, string name, int items, int documents);

    /// <summary>
    /// Logs at error <c>Backups need attention. {problem}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="problem">What's wrong.</param>
    [LoggerMessage(LogLevel.Error, "Backups need attention. {problem}")]
    public static partial void LogBackupProblem(this ILogger logger, string problem);

    /// <summary>
    /// Logs at information <c>Backups are working again, after failing since {failingSince}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="failingSince">When they started failing, in UTC.</param>
    [LoggerMessage(LogLevel.Information, "Backups are working again, after failing since {failingSince}")]
    public static partial void LogBackupsRecovered(this ILogger logger, DateTime failingSince);

    /// <summary>
    /// Logs at error <c>Couldn't tell admin {userId} that backups need attention</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">Why.</param>
    /// <param name="userId">The admin.</param>
    [LoggerMessage(LogLevel.Error, "Couldn't tell admin {userId} that backups need attention")]
    public static partial void LogBackupNoticeFailed(this ILogger logger, Exception exception, Guid userId);

    /// <summary>
    /// Logs at information <c>Added user {userId} to their own household, {how}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="how">Whether a new member was added or one they'd added by hand became them.</param>
    [LoggerMessage(LogLevel.Information, "Added user {userId} to their own household, {how}")]
    public static partial void LogSelfMemberAdded(this ILogger logger, Guid userId, string how);

    /// <summary>
    /// Logs at warning <c>Couldn't add user {userId} to their own household, a member linked to someone else has
    /// their name</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning,
        "Couldn't add user {userId} to their own household, a member linked to someone else has their name")]
    public static partial void LogSelfMemberNameTaken(this ILogger logger, Guid userId);

    /// <summary>
    /// Logs at error: <c>{step} failed for user {userId} after an import or its undo</c>. What was imported or
    /// undone is saved, the next sync runs the step again.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="step">The step, e.g. Apply rules.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Error, "{step} failed for user {userId} after an import or its undo")]
    public static partial void LogImportStepFailed(this ILogger logger, Exception exception, string step,
        Guid userId);

    /// <summary>
    /// Logs at warning <c>Couldn't tell {aggregator} to stop reading the bank of connection {connectionId} for user
    /// {userId}, it's removed all the same</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">Why.</param>
    /// <param name="aggregator">The service.</param>
    /// <param name="connectionId">The connection.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning,
        "Couldn't tell {aggregator} to stop reading the bank of connection {connectionId} for user {userId}, " +
        "it's removed all the same")]
    public static partial void LogConnectionRevokeFailed(this ILogger logger, Exception exception, string aggregator,
        Guid connectionId, Guid userId);

    /// <summary>
    /// Logs at information <c>Removed connection {connectionId} for user {userId} with {accounts} accounts,
    /// {transactions} transactions and {documents} documents</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionId">The connection.</param>
    /// <param name="userId">The user.</param>
    /// <param name="accounts">How many accounts went.</param>
    /// <param name="transactions">How many transactions went.</param>
    /// <param name="documents">How many documents went.</param>
    [LoggerMessage(LogLevel.Information,
        "Removed connection {connectionId} for user {userId} with {accounts} accounts, {transactions} " +
        "transactions and {documents} documents")]
    public static partial void LogConnectionRemoved(this ILogger logger, Guid connectionId, Guid userId,
        int accounts, int transactions, int documents);

    /// <summary>
    /// Logs at information <c>User {userId} {change} syncing connection {connectionId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="change">Paused or resumed.</param>
    /// <param name="connectionId">The connection.</param>
    [LoggerMessage(LogLevel.Information, "User {userId} {change} syncing connection {connectionId}")]
    public static partial void LogConnectionSyncChanged(this ILogger logger, Guid userId, string change,
        Guid connectionId);

    /// <summary>
    /// Logs at error <c>{step} failed for user {userId} after removing a bank connection</c>. The removal is saved,
    /// the next sync runs the step again.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="step">The step, e.g. Sync bills.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Error, "{step} failed for user {userId} after removing a bank connection")]
    public static partial void LogConnectionRemovalStepFailed(this ILogger logger, Exception exception, string step,
        Guid userId);

    /// <summary>
    /// Logs at warning <c>A cached {name} for user {userId} wouldn't decrypt, so it was worked out again</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="name">The result's name.</param>
    /// <param name="userId">The user.</param>
    [LoggerMessage(LogLevel.Warning, "A cached {name} for user {userId} wouldn't decrypt, so it was worked out again")]
    public static partial void LogCachedResultUnreadable(this ILogger logger, Exception exception, string name,
        Guid userId);
}
