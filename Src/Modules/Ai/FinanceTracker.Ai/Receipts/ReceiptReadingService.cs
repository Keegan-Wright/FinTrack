using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Ai.Receipts;

/// <summary>
/// Reads new receipts in the background, every <see cref="Interval"/>, for each user with AI turned on, as them. Only
/// runs while the install has the chat on.
/// </summary>
/// <param name="aiSettings">Says whether the chat is on.</param>
/// <param name="contextFactory">Reads who has AI turned on.</param>
/// <param name="userScopeFactory">Makes a scope for each user, so their receipts are read as them.</param>
/// <param name="timeProvider">The clock the waits run on.</param>
/// <param name="logger">Logs what failed.</param>
public sealed class ReceiptReadingService(AiSettings aiSettings,
    IDbContextFactory<FinanceTrackerAiContext> contextFactory, IUserScopeFactory userScopeFactory,
    TimeProvider timeProvider, ILogger<ReceiptReadingService> logger) : BackgroundService
{
    /// <summary>
    /// How often new receipts are looked for.
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!aiSettings.ChatEnabled)
        {
            return;
        }

        using PeriodicTimer timer = new(Interval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ReadAllAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping
        }
    }

    /// <summary>
    /// Reads every user's new receipts, stopping when the AI server can't be reached so it's tried again next time.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    internal async Task ReadAllAsync(CancellationToken cancellationToken)
    {
        List<Guid> userIds;
        await using (FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken))
        {
            userIds = await context.UserSettings.AsNoTracking()
                .Where(static x => x.OptedIn)
                .Select(static x => x.UserId)
                .ToListAsync(cancellationToken);
        }

        foreach (Guid userId in userIds)
        {
            if (!await ReadForAsync(userId, cancellationToken))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Reads one user's new receipts, as them.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether to carry on with the next user, not when the AI server couldn't be reached.</returns>
    private async Task<bool> ReadForAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = userScopeFactory.CreateUserScope(userId);
        IReceiptReader receiptReader = scope.ServiceProvider.GetRequiredService<IReceiptReader>();
        try
        {
            int read = await receiptReader.ReadUnreadAsync(cancellationToken);
            if (read > 0)
            {
                logger.LogReceiptsRead(read, userId);
            }

            return true;
        }
        catch (AiBusyException)
        {
            // They're chatting, their receipts wait for the next time
            return true;
        }
        catch (AiProviderUnavailableException)
        {
            return false;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // One user's failure, e.g. a file missing from the volume, mustn't stop everyone else's
            logger.LogReceiptsFailed(userId, ex);
            return true;
        }
    }
}
