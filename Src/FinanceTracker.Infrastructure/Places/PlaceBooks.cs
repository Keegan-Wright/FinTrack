using FinanceTracker.Domain.Places;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Places;

/// <summary>
/// Reads how people name places, see <see cref="PlaceRename"/>.
/// </summary>
internal static class PlaceBooks
{
    /// <summary>
    /// How each of <paramref name="people"/> names places, for running their rules.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="people">The people.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<PlaceBook> ForAsync(FinanceTrackerContext context, IReadOnlyCollection<Guid> people,
        CancellationToken cancellationToken)
    {
        List<PlaceRename> renames = await context.PlaceRenames.AsNoTracking()
            .Where(x => people.Contains(x.UserId))
            .ToListAsync(cancellationToken);
        return new PlaceBook(renames);
    }

    /// <summary>
    /// How <paramref name="userId"/> names places.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<PlaceNamer> ForUserAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        List<PlaceRename> renames = await context.PlaceRenames.OwnedBy(userId).AsNoTracking()
            .ToListAsync(cancellationToken);
        return new PlaceNamer(renames);
    }
}
