using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// What users change through the app, one shape for all of them so the logs can be searched by
/// <c>action</c>, <c>entity</c> and <c>entityId</c>. Ids only, never names or amounts.
/// </summary>
/// <remarks>
/// The methods take the logger as a <c>this</c> parameter rather than sitting in an <c>extension</c> block, as the
/// logging source generator only recognises the classic form.
/// </remarks>
public static partial class ChangeLoggerMessages
{
    /// <summary>
    /// A change to one thing, e.g. "User x created rule y".
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="action">What they did, e.g. <c>created</c>.</param>
    /// <param name="entity">What it was, e.g. <c>rule</c>.</param>
    /// <param name="entityId">Its id.</param>
    [LoggerMessage(LogLevel.Information, "User {userId} {action} {entity} {entityId}")]
    public static partial void LogChanged(this ILogger logger, Guid userId, string action, string entity,
        Guid entityId);

    /// <summary>
    /// A change to something of theirs with no single id, e.g. "User x reordered their rules".
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="action">What they did, e.g. <c>created</c>.</param>
    /// <param name="entity">What it was, e.g. <c>rule</c>.</param>
    [LoggerMessage(LogLevel.Information, "User {userId} {action} their {entity}")]
    public static partial void LogChangedTheir(this ILogger logger, Guid userId, string action, string entity);

    /// <summary>
    /// One change to many things at once, e.g. "User x tagged 48 transactions".
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="action">What they did, e.g. <c>tagged</c>.</param>
    /// <param name="count">How many they changed.</param>
    /// <param name="entity">What they were, e.g. <c>transactions</c>.</param>
    [LoggerMessage(LogLevel.Information, "User {userId} {action} {count} {entity}")]
    public static partial void LogChangedMany(this ILogger logger, Guid userId, string action, int count,
        string entity);

    /// <summary>
    /// Logs at information: <c>User {userId} ran job {job} now</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="job">The job.</param>
    [LoggerMessage(LogLevel.Information, "User {userId} ran job {job} now")]
    public static partial void LogJobRunNow(this ILogger logger, Guid userId, string job);

    /// <summary>
    /// Logs at information: <c>User {userId} changed job {job}'s settings: enabled {enabled}, schedule {schedule}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="job">The job.</param>
    /// <param name="enabled">Whether it's enabled.</param>
    /// <param name="schedule">Its cron expression.</param>
    [LoggerMessage(LogLevel.Information,
        "User {userId} changed job {job}'s settings: enabled {enabled}, schedule {schedule}")]
    public static partial void LogJobSettingsChanged(this ILogger logger, Guid userId, string job, bool enabled,
        string schedule);

    /// <summary>
    /// Logs at information: <c>User {userId} exported {export}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="export">What was exported.</param>
    [LoggerMessage(LogLevel.Information, "User {userId} exported {export}")]
    public static partial void LogExported(this ILogger logger, Guid userId, string export);

    /// <summary>
    /// Logs at information: <c>User {userId} imported {added} transactions into account {accountId} as import
    /// {importId}, leaving out {skipped}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="added">How many transactions came in.</param>
    /// <param name="accountId">The account they went into.</param>
    /// <param name="importId">The import.</param>
    /// <param name="skipped">How many were left out as already there.</param>
    [LoggerMessage(LogLevel.Information,
        "User {userId} imported {added} transactions into account {accountId} as import {importId}, " +
        "leaving out {skipped}")]
    public static partial void LogImported(this ILogger logger, Guid userId, int added, Guid accountId,
        Guid importId, int skipped);

    /// <summary>
    /// The user brought another app's export over.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="added">How many transactions came in.</param>
    /// <param name="tagged">How many already here took its tags, splits or notes.</param>
    /// <param name="tags">How many tags were made.</param>
    /// <param name="budgets">How many budgets were made.</param>
    /// <param name="rules">How many rules were made.</param>
    [LoggerMessage(LogLevel.Information,
        "User {userId} brought over another app's export, adding {added} transactions, {tags} tags, {budgets} " +
        "budgets and {rules} rules, and tagging {tagged} transactions already here")]
    public static partial void LogImportedFromApp(this ILogger logger, Guid userId, int added, int tagged, int tags,
        int budgets, int rules);

    /// <summary>
    /// Logs at information: <c>User {userId} undid import {importId}, deleting {deleted} transactions and
    /// {documents} documents</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">The user.</param>
    /// <param name="importId">The import.</param>
    /// <param name="deleted">How many transactions were deleted.</param>
    /// <param name="documents">How many documents went with them.</param>
    [LoggerMessage(LogLevel.Information,
        "User {userId} undid import {importId}, deleting {deleted} transactions and {documents} documents")]
    public static partial void LogImportUndone(this ILogger logger, Guid userId, Guid importId, int deleted,
        int documents);
}
