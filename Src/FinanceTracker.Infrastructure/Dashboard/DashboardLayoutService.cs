using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Dashboard;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Dashboard;

/// <inheritdoc cref="IDashboardLayoutService"/>
/// <remarks>
/// Cards are kept by name, so a card the app no longer has is left out when read rather than failing.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IDashboardLayoutService>]
public class DashboardLayoutService : ServiceBase<DashboardLayoutService>, IDashboardLayoutService
{
    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    public DashboardLayoutService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<DashboardLayoutService> logger)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
    }

    /// <inheritdoc/>
    public async Task<DashboardCards> GetLayoutAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DashboardLayout? layout = await context.DashboardLayouts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == UserId, cancellationToken);

        if (layout is null)
        {
            return new DashboardCards();
        }

        return ToCards(layout);
    }

    /// <inheritdoc/>
    public async Task<DashboardCards> SaveLayoutAsync(DashboardCards layout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(layout);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DashboardLayout? saved = await context.DashboardLayouts
            .SingleOrDefaultAsync(x => x.UserId == UserId, cancellationToken);

        if (saved is null)
        {
            saved = new DashboardLayout(UserId);
            context.DashboardLayouts.Add(saved);
        }

        saved.Arrange(Names(layout.Order), Names(layout.Hidden));
        await context.SaveChangesAsync(cancellationToken);

        return ToCards(saved);
    }

    /// <inheritdoc/>
    public async Task ResetLayoutAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await context.DashboardLayouts
            .Where(x => x.UserId == UserId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// The layout as the API gives it.
    /// </summary>
    /// <param name="layout">The layout as kept.</param>
    private static DashboardCards ToCards(DashboardLayout layout) => new()
    {
        Order = Known(layout.Order),
        Hidden = Known(layout.Hidden)
    };

    /// <summary>
    /// The cards as they're kept, by name.
    /// </summary>
    /// <param name="cards">The cards.</param>
    private static List<string> Names(IEnumerable<DashboardCard> cards) =>
        cards.Select(static x => x.ToString()).ToList();

    /// <summary>
    /// The cards named that the app still has.
    /// </summary>
    /// <param name="names">The cards' names.</param>
    private static List<DashboardCard> Known(IEnumerable<string> names)
    {
        List<DashboardCard> cards = [];

        foreach (string name in names)
        {
            if (Enum.TryParse(name, ignoreCase: false, out DashboardCard card) && Enum.IsDefined(card))
            {
                cards.Add(card);
            }
        }

        return cards;
    }
}
