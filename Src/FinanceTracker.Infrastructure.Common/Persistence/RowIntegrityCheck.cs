using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Common.Persistence;

/// <summary>
/// Checks one loaded row against its integrity tag, see <see cref="RowIntegrity"/>. A row whose tag doesn't match was
/// changed outside the app, so it's refused, logged and counted rather than shown. A row without a tag yet is let
/// through and logged, and tagged at startup. One tagged in an older format is only let through while startup tags it
/// again, see <see cref="IEncryptedContext.AcceptsOutdatedRowTags"/>, and refused like a mismatch otherwise.
/// </summary>
internal static class RowIntegrityCheck
{
    /// <summary>
    /// Checks the row, throwing when it doesn't match its tag.
    /// </summary>
    /// <param name="context">The context loading it.</param>
    /// <param name="entityType">Its entity type.</param>
    /// <param name="entity">Its entity, which its complex types' values are read from.</param>
    /// <param name="tag">Its tag, null when it has none.</param>
    /// <param name="valueOf">Each of the row's own covered properties' values as loaded.</param>
    /// <exception cref="RowIntegrityException">The row doesn't match its tag.</exception>
    public static void Verify(DbContext context, IEntityType entityType, object entity, string? tag,
        Func<IProperty, object?> valueOf)
    {
        string table = entityType.GetTableName() ?? entityType.Name;

        if (tag is null)
        {
            LoggerFor(context)?.LogRowIntegrityTagMissing(table, IdOf(entityType, valueOf));

            return;
        }

        if (!RowIntegrity.IsCurrentFormat(tag))
        {
            if (EncryptedContexts.Of(context).AcceptsOutdatedRowTags)
            {
                LoggerFor(context)?.LogRowIntegrityTagOutdated(table, IdOf(entityType, valueOf));

                return;
            }

            // Startup tags every row at the current format before anything else loads, so this was written since
            Refuse(context, entityType, table, valueOf);
        }

        byte[] content = RowIntegrity.Content(entityType, valueOf, entity);
        bool valid;

        try
        {
            valid = RowIntegrity.IsValid(EncryptedContexts.Of(context).EncryptionService, tag, content);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }

        if (!valid)
        {
            Refuse(context, entityType, table, valueOf);
        }
    }

    /// <summary>
    /// Logs and counts a row that fails its check, then refuses it.
    /// </summary>
    /// <param name="context">The context loading it.</param>
    /// <param name="entityType">Its entity type.</param>
    /// <param name="table">Its table.</param>
    /// <param name="valueOf">Each of the row's own covered properties' values as loaded.</param>
    /// <exception cref="RowIntegrityException">Always.</exception>
    [DoesNotReturn]
    private static void Refuse(DbContext context, IEntityType entityType, string table,
        Func<IProperty, object?> valueOf)
    {
        string id = IdOf(entityType, valueOf);
        LoggerFor(context)?.LogRowIntegrityFailed(table, id);
        AppService<FinTrackMetrics>(context)?.RowIntegrityFailed(table);
        throw new RowIntegrityException(table, id);
    }

    /// <summary>
    /// The row's key, its columns' values joined by commas.
    /// </summary>
    /// <param name="entityType">Its entity type.</param>
    /// <param name="valueOf">Each of the row's own properties' values.</param>
    private static string IdOf(IEntityType entityType, Func<IProperty, object?> valueOf) =>
        string.Join(",", entityType.FindPrimaryKey()!.Properties.Select(valueOf));

    /// <summary>
    /// The logger, null for a context made without the app's services, e.g. at design time.
    /// </summary>
    /// <param name="context">The context loading the row.</param>
    private static ILogger? LoggerFor(DbContext context) =>
        AppService<ILoggerFactory>(context)?.CreateLogger(typeof(RowIntegrityCheck));

    /// <summary>
    /// One of the app's services, null for a context made without them.
    /// </summary>
    /// <param name="context">The context loading the row.</param>
    private static T? AppService<T>(DbContext context) where T : class =>
        context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.ApplicationServiceProvider
            ?.GetService<T>();
}
