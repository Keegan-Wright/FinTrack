using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Sharing;

/// <inheritdoc cref="ISharingActivityLog"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISharingActivityLog>]
public sealed class SharingActivityLog : ServiceBase<SharingActivityLog>, ISharingActivityLog
{
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    public SharingActivityLog(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<SharingActivityLog> logger,
        TimeProvider timeProvider) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SharingActivityLine> GetActivityAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DateTime since = _timeProvider.UtcNow - SharingActivity.KeptFor;

        List<SharingActivity> activities = await context.SharingActivities.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.At >= since)
            .ToListAsync(cancellationToken);
        if (activities.Count == 0)
        {
            yield break;
        }

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        List<ActivityGroup> groups = activities
            .GroupBy(x => new ActivityKey(x.ActorId, x.Thing, x.Change, x.At.LocalDayIn(timeZone)))
            .Select(static x => new ActivityGroup(x.Key, x.Select(static y => y.ThingId).Distinct().ToList(),
                x.Max(static y => y.At)))
            .OrderByDescending(static x => x.LastAt)
            .ToList();

        List<Guid> actorIds = groups.Select(static x => x.Key.ActorId).Distinct().ToList();

        Dictionary<Guid, string> actors = (await context.Users.AsNoTracking()
                .Where(x => actorIds.Contains(x.Id))
                .ToListAsync(cancellationToken))
            .ToDictionary(static x => x.Id, PersonNames.Full);

        Dictionary<Guid, string> names = await NamesAsync(context, groups, cancellationToken);

        foreach (ActivityGroup group in groups)
        {
            yield return new SharingActivityLine
            {
                Who = actors.GetValueOrDefault(group.Key.ActorId, "Someone"),
                What = SharingActivityText.What(group.Key.Change, group.Key.Thing, group.ThingIds, names),
                On = group.Key.On,
                LastAt = group.LastAt
            };
        }
    }

    /// <summary>
    /// The names of the things changed alone, the only ones named, by id.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="groups">The activity, grouped.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> NamesAsync(FinanceTrackerContext context,
        List<ActivityGroup> groups, CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> names = [];
        foreach (IGrouping<SharedThing, ActivityGroup> byThing in groups
                     .Where(static x => x.ThingIds.Count == 1 && x.Key.Change != SharedChange.Removed)
                     .GroupBy(static x => x.Key.Thing))
        {
            List<Guid> ids = byThing.Select(static x => x.ThingIds[0]).Distinct().ToList();
            foreach ((Guid id, string name) in await NamesOfAsync(context, byThing.Key, ids, cancellationToken))
            {
                names[id] = name;
            }
        }

        return names;
    }

    /// <summary>
    /// The names of <paramref name="ids"/>, things of the kind <paramref name="thing"/>. Names are encrypted, so
    /// they're read whole.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="thing">The kind of thing.</param>
    /// <param name="ids">Which.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<(Guid Id, string Name)>> NamesOfAsync(FinanceTrackerContext context,
        SharedThing thing, List<Guid> ids, CancellationToken cancellationToken)
    {
        switch (thing)
        {
            case SharedThing.Transaction:
                return (await context.BankTransactions.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Description));
            case SharedThing.Account:
                return (await context.BankAccounts.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.DisplayName));
            case SharedThing.Tag:
                return (await context.CustomClassifications.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Tag));
            case SharedThing.Bill:
                return (await context.Bills.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));
            case SharedThing.Debt:
                return (await context.Debts.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));
            case SharedThing.Rule:
                return (await context.Rules.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));
            case SharedThing.Budget:
                return (await context.Budgets.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));
            case SharedThing.SavingsGoal:
                return (await context.SavingsGoals.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));
            case SharedThing.CalendarEvent:
                return (await context.CalendarEvents.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Title));
            case SharedThing.SavedView:
                return (await context.SavedViews.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));
            case SharedThing.Asset:
                return (await context.Assets.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));
            case SharedThing.Renewal:
                return (await context.Renewals.AsNoTracking().Where(x => ids.Contains(x.Id))
                    .ToListAsync(cancellationToken)).ConvertAll(static x => (x.Id, x.Name));

            default:
                return [];
        }
    }

    /// <summary>
    /// What a line is for. Who, what kind of thing, what they did and the day.
    /// </summary>
    /// <param name="ActorId">Who did it.</param>
    /// <param name="Thing">The kind of thing.</param>
    /// <param name="Change">What they did.</param>
    /// <param name="On">The day, where the user is.</param>
    private sealed record ActivityKey(Guid ActorId, SharedThing Thing, SharedChange Change, DateOnly On);

    /// <summary>
    /// The activity for a line.
    /// </summary>
    /// <param name="Key">What it's for.</param>
    /// <param name="ThingIds">The things, each once.</param>
    /// <param name="LastAt">When the last was.</param>
    private sealed record ActivityGroup(ActivityKey Key, List<Guid> ThingIds, DateTime LastAt);
}
