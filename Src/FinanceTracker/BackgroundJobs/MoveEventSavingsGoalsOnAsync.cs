using System.Diagnostics;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure;
using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Quartz;

namespace FinanceTracker.BackgroundJobs;

/// <summary>
/// Moves on the savings goal of each yearly event that rolls its goal on, once the day it was saving for has
/// passed, see <see cref="CalendarEvent.MoveGoalOn"/>. Aims each bill's savings goal at its next payment too, so it
/// rolls on once a payment is due, see <see cref="Bill.AimGoal"/>.
/// </summary>
public class MoveEventSavingsGoalsOnAsync : IJob
{
    private readonly IDbContextFactory<FinanceTrackerContext> _dbContextFactory;
    private readonly TimeProvider _timeProvider;

    /// <param name="dbContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="timeProvider">The clock.</param>
    public MoveEventSavingsGoalsOnAsync(IDbContextFactory<FinanceTrackerContext> dbContextFactory,
        TimeProvider timeProvider)
    {
        _dbContextFactory = dbContextFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken) =>
        await MoveGoalsOnAsync(cancellationToken);

    /// <summary>
    /// Moves each rolling event's goal on to the event's next date once its date has passed.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task MoveGoalsOnAsync(CancellationToken cancellationToken)
    {
        using Activity? activity = FinTrackActivitySources.App.StartActivity(nameof(MoveEventSavingsGoalsOnAsync));

        await using FinanceTrackerContext dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Rolling on and the goal are kept in the clear, so only these events are loaded
        List<CalendarEvent> rolling = await dbContext.CalendarEvents
            .Where(static x => x.RollsGoalOn && x.SavingsGoalId != null)
            .ToListAsync(cancellationToken);

        // A bill's goal is kept in the clear for the same reason
        List<Bill> saving = await dbContext.Bills
            .Where(static x => x.SavingsGoalId != null)
            .ToListAsync(cancellationToken);

        List<Guid> goalIds = rolling.Select(static x => x.SavingsGoalId!.Value)
            .Concat(saving.Select(static x => x.SavingsGoalId!.Value))
            .Distinct()
            .ToList();
        Dictionary<Guid, SavingsGoal> goals = await dbContext.SavingsGoals
            .Where(x => goalIds.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, cancellationToken);

        DateOnly today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
        int moved = 0;
        foreach (CalendarEvent calendarEvent in rolling)
        {
            if (goals.TryGetValue(calendarEvent.SavingsGoalId!.Value, out SavingsGoal? goal) &&
                calendarEvent.MoveGoalOn(goal, today))
            {
                moved++;
            }
        }

        int aimed = 0;
        foreach (Bill bill in saving)
        {
            if (goals.TryGetValue(bill.SavingsGoalId!.Value, out SavingsGoal? goal) && bill.AimGoal(goal, today))
            {
                aimed++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        activity?.AddEvent(new ActivityEvent($"Moved on {moved} event savings goals"));
        activity?.AddEvent(new ActivityEvent($"Aimed {aimed} bill savings goals at their next payment"));
    }
}
