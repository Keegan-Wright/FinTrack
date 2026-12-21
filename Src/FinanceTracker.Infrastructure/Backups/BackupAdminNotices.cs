using FinanceTracker.Contracts.Auth;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupAdminNotices"/> raising <see cref="NotificationKind.BackupFailed"/> through each admin's own
/// <see cref="INotifier"/>, so it goes wherever they want that kind.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it's only used when backups are turned on.
/// </remarks>
public sealed class BackupAdminNotices : IBackupAdminNotices
{
    /// <summary>
    /// Where admins deal with it, relative to the app.
    /// </summary>
    private const string BackupsLink = "Backups";

    private readonly IDbContextFactory<FinanceTrackerContext> _financeTrackerContextFactory;
    private readonly IUserScopeFactory _userScopeFactory;
    private readonly ILogger<BackupAdminNotices> _logger;

    /// <param name="financeTrackerContextFactory">Makes the contexts it finds the admins through.</param>
    /// <param name="userScopeFactory">Makes a scope acting as each admin.</param>
    /// <param name="logger">Its logger.</param>
    public BackupAdminNotices(IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        IUserScopeFactory userScopeFactory, ILogger<BackupAdminNotices> logger)
    {
        _financeTrackerContextFactory = financeTrackerContextFactory;
        _userScopeFactory = userScopeFactory;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(DateTime failingSince, string problem, CancellationToken cancellationToken)
    {
        // Keyed by when this run of failures started, so each admin is told once until a check passes again
        string key = $"backup-failed:{failingSince:yyyyMMddHHmmss}";
        string message = $"{problem} Until it's put right, FinTrack's backups may not be there to restore from.";

        foreach (Guid adminId in await AdminsAsync(cancellationToken))
        {
            try
            {
                await using AsyncServiceScope scope = _userScopeFactory.CreateUserScope(adminId);

                await scope.ServiceProvider.GetRequiredService<INotifier>().NotifyAsync(NotificationKind.BackupFailed,
                    key, "Backups need attention", message, BackupsLink, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // One admin's settings failing shouldn't stop the others being told
                _logger.LogBackupNoticeFailed(ex, adminId);
            }
        }
    }

    /// <summary>
    /// Every admin an admin hasn't locked, who could sign in to deal with it.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<Guid>> AdminsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        IQueryable<Guid> adminRoles = context.Roles
            .Where(static x => x.Name == FinTrackRoles.Admin)
            .Select(static x => x.Id);

        return await context.UserRoles
            .Where(x => adminRoles.Contains(x.RoleId))
            .Select(static x => x.UserId)
            .Where(id => !context.Users.Any(u => u.Id == id && u.LockoutEnd == FinanceTrackerUser.LockedByAdminUntil))
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
