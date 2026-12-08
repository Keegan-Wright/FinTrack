using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Places;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Places;

/// <inheritdoc cref="IPlacesService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IPlacesService>]
public sealed class PlacesService : ServiceBase<PlacesService>, IPlacesService
{
    private readonly IAccountScope _accountScope;
    private readonly IRuleApplicationService _ruleApplicationService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts the user sees.</param>
    /// <param name="ruleApplicationService">Runs rules that look at the place again after a rename.</param>
    public PlacesService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<PlacesService> logger,
        IAccountScope accountScope, IRuleApplicationService ruleApplicationService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
        _ruleApplicationService = ruleApplicationService;
    }

    /// <inheritdoc/>
    public async Task<KnownPlaces> GetKnownPlacesAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        List<TransactionFacts> transactions = await TransactionFacts
            .Read(context.BankTransactions.InView(view))
            .ToListAsync(cancellationToken);
        PlaceNamer namer = await PlaceBooks.ForUserAsync(context, UserId, cancellationToken);

        // Money moved to an account the user can't see wasn't spent at a place, and its description isn't theirs
        IEnumerable<string> names = transactions
            .Where(x => !view.IsPrivateTransfer(x) && !view.IsPossiblePrivateTransfer(x))
            .Select(x => namer.NameOf(x.Description));

        return new KnownPlaces
        {
            Names =
            [
                .. names.DistinctBy(PlaceNames.Key, StringComparer.Ordinal)
                    .Order(StringComparer.CurrentCultureIgnoreCase)
            ]
        };
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<RenamedPlace> GetRenamedPlacesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<PlaceRename> renames = await context.PlaceRenames.OwnedBy(UserId).AsNoTracking()
            .ToListAsync(cancellationToken);
        foreach (PlaceRename rename in renames.OrderBy(static x => x.Key, StringComparer.Ordinal))
        {
            yield return new RenamedPlace { Place = rename.Key, Name = rename.Name };
        }
    }

    /// <inheritdoc/>
    public async Task RenamePlaceAsync(RenamePlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<PlaceRename> renames = await context.PlaceRenames.OwnedBy(UserId).ToListAsync(cancellationToken);
        string place = PlaceNames.Key(request.Place);

        // Every place the bank names that the user already calls this
        foreach (PlaceRename rename in renames.Where(x => PlaceNames.Key(x.Name) == place))
        {
            rename.Rename(request.Name);
        }

        // And the place the bank names this, unless the user calls that something else already
        if (!renames.Exists(x => x.Key == place))
        {
            context.PlaceRenames.Add(new PlaceRename(UserId, request.Place, request.Name));
        }

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "renamed", "place");

        await _ruleApplicationService.ReapplyPlaceRulesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task ResetPlaceAsync(ResetPlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        string place = PlaceNames.Key(request.BankName);
        List<PlaceRename> renames = await context.PlaceRenames.OwnedBy(UserId).ToListAsync(cancellationToken);
        PlaceRename? rename = renames.Find(x => x.Key == place);
        if (rename is null)
        {
            return;
        }

        context.PlaceRenames.Remove(rename);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "reset", "place name");

        await _ruleApplicationService.ReapplyPlaceRulesAsync(cancellationToken);
    }
}
