using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's what ifs saved by name, to try on the forecast again with
/// <see cref="IForecastService.WhatIfAsync"/>. Nothing in them changes anything real.
/// </summary>
public interface IForecastScenariosService
{
    /// <summary>
    /// The user's saved what ifs, by name.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<ForecastScenario> GetScenariosAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves a what if. Validate it with <see cref="Validation.SaveForecastScenarioValidator"/> first.
    /// </summary>
    /// <param name="scenario">Its name and changes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The what if as saved, with its new id.</returns>
    Task<ForecastScenario> AddScenarioAsync(SaveForecastScenario scenario, CancellationToken cancellationToken);

    /// <summary>
    /// Renames a saved what if and replaces its changes. Validate it with
    /// <see cref="Validation.SaveForecastScenarioValidator"/> first.
    /// </summary>
    /// <param name="id">The what if.</param>
    /// <param name="scenario">Its name and changes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user has no what if with <paramref name="id"/>.</exception>
    Task<ForecastScenario> UpdateScenarioAsync(Guid id, SaveForecastScenario scenario,
        CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a saved what if.
    /// </summary>
    /// <param name="id">The what if.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user has no what if with <paramref name="id"/>.</exception>
    Task DeleteScenarioAsync(Guid id, CancellationToken cancellationToken);
}
