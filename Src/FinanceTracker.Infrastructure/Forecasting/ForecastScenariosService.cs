using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainScenario = FinanceTracker.Domain.Forecasting.ForecastScenario;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <inheritdoc cref="IForecastScenariosService"/>
/// <remarks>
/// Each what if is the user's own, never shared. Names are encrypted, so they're ordered once decrypted.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IForecastScenariosService>]
public class ForecastScenariosService : ServiceBase<ForecastScenariosService>, IForecastScenariosService
{
    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    public ForecastScenariosService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<ForecastScenariosService> logger)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<ForecastScenario> GetScenariosAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<DomainScenario> scenarios = await context.ForecastScenarios.OwnedBy(UserId).AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (DomainScenario scenario in scenarios.OrderBy(static x => x.Name,
                     StringComparer.CurrentCultureIgnoreCase))
        {
            yield return ForecastScenarioMapper.ToContract(scenario);
        }
    }

    /// <inheritdoc/>
    public async Task<ForecastScenario> AddScenarioAsync(SaveForecastScenario scenario,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainScenario added = new(UserId, scenario.Name,
            scenario.Changes.Select(ForecastScenarioMapper.ToDomain));

        context.ForecastScenarios.Add(added);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "created", "what if", added.Id);

        return ForecastScenarioMapper.ToContract(added);
    }

    /// <inheritdoc/>
    public async Task<ForecastScenario> UpdateScenarioAsync(Guid id, SaveForecastScenario scenario,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainScenario saved = await context.ForecastScenarios.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "what if", cancellationToken);

        saved.Change(scenario.Name, scenario.Changes.Select(ForecastScenarioMapper.ToDomain));
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "updated", "what if", id);

        return ForecastScenarioMapper.ToContract(saved);
    }

    /// <inheritdoc/>
    public async Task DeleteScenarioAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainScenario saved = await context.ForecastScenarios.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "what if", cancellationToken);

        context.ForecastScenarios.Remove(saved);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "deleted", "what if", id);
    }
}
