using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.PayPeriods;

/// <inheritdoc cref="IPaySyncService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IPaySyncService>]
public class PaySyncService : ServiceBase<PaySyncService>, IPaySyncService
{
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    public PaySyncService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<PaySyncService> logger,
        TimeProvider timeProvider) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<bool> SyncAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        IReadOnlyList<DetectedPay> detected =
            await PayTransactions.DetectAsync(context, UserId, _timeProvider, cancellationToken);

        PaySchedule? schedule = await context.PaySchedules.OwnedBy(UserId).SingleOrDefaultAsync(cancellationToken);

        if (schedule is null)
        {
            if (detected.Count == 0)
            {
                CurrentActivity.Tag(
                    (TelemetryTags.PayIncomes, 0),
                    (TelemetryTags.PayDays, 0),
                    (TelemetryTags.PayChosen, false),
                    (TelemetryTags.PayOff, false));

                return false;
            }

            schedule = new PaySchedule(UserId, detected[0]);
            context.PaySchedules.Add(schedule);
        }
        else
        {
            schedule.Update(detected);
        }

        // The user's own income follows their pay until they give one themselves
        HouseholdMember? self = await context.HouseholdMembers.OwnedBy(UserId)
            .SingleOrDefaultAsync(static x => x.IsSelf, cancellationToken);

        self?.FollowPay(schedule.Amount);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogSyncedPay(UserId, detected.Count, schedule.PayDays.Count, schedule.IsChosen, schedule.IsOff);

        CurrentActivity.Tag(
            (TelemetryTags.PayIncomes, detected.Count),
            (TelemetryTags.PayDays, schedule.PayDays.Count),
            (TelemetryTags.PayChosen, schedule.IsChosen),
            (TelemetryTags.PayOff, schedule.IsOff));

        return true;
    }
}
