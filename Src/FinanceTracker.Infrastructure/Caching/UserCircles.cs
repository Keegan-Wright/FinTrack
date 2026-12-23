using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Caching;

/// <summary>
/// Everyone whose data can reach a user's figures, the data owners a cached result is keyed on, see
/// <see cref="IUserResultCache"/>. Data only crosses between users through a link, a household member linked to a
/// user or a joint account, so it's everyone reachable from the user through those, however many steps away. Sam's
/// household budget can count an account Chris shares with Sam, so what Alex sees of it depends on Chris.
/// </summary>
/// <remarks>
/// More than any one result needs, so it's right for every result without working out each one's owners. Links in
/// any state count, an ended link costs nothing but the odd result worked out again. Anyone joining or leaving the
/// circle changes it, and with it the cache key.
/// </remarks>
internal static class UserCircles
{
    /// <summary>
    /// <paramref name="userId"/> and everyone reachable from them, see <see cref="UserCircles"/>.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<HashSet<Guid>> ForAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, List<Guid>> connections = await ConnectionsAsync(context, cancellationToken);

        HashSet<Guid> circle = [userId];
        Queue<Guid> toVisit = new([userId]);

        while (toVisit.TryDequeue(out Guid user))
        {
            foreach (Guid other in connections.GetValueOrDefault(user, []))
            {
                if (circle.Add(other))
                {
                    toVisit.Enqueue(other);
                }
            }
        }

        return circle;
    }

    /// <summary>
    /// Who's connected to whom, both ways round, by user. Only ids are read, never anything about the people.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, List<Guid>>> ConnectionsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        var links = await context.UserLinks.AsNoTracking()
            .Select(static x => new { First = x.FirstOfPair, Second = x.SecondOfPair })
            .ToListAsync(cancellationToken);

        var members = await context.HouseholdMembers.AsNoTracking()
            .Where(static x => x.LinkedUserId != null)
            .Select(static x => new { First = x.UserId, Second = x.LinkedUserId!.Value })
            .ToListAsync(cancellationToken);

        var joints = await (
                from joint in context.JointAccounts
                join hiddenCopy in context.BankAccounts on joint.HiddenAccountId equals hiddenCopy.Id
                join shownCopy in context.BankAccounts on joint.ShownAccountId equals shownCopy.Id
                select new { First = hiddenCopy.UserId, Second = shownCopy.UserId })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        Dictionary<Guid, List<Guid>> connections = [];

        foreach (var pair in links.Concat(members).Concat(joints))
        {
            Connect(connections, pair.First, pair.Second);
            Connect(connections, pair.Second, pair.First);
        }

        return connections;
    }

    /// <summary>
    /// Notes that <paramref name="from"/> is connected to <paramref name="to"/>.
    /// </summary>
    /// <param name="connections">Who's connected to whom so far.</param>
    /// <param name="from">One user.</param>
    /// <param name="to">The other.</param>
    private static void Connect(Dictionary<Guid, List<Guid>> connections, Guid from, Guid to)
    {
        if (!connections.TryGetValue(from, out List<Guid>? others))
        {
            others = [];
            connections[from] = others;
        }

        others.Add(to);
    }
}
