using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="ITaxYearService"/> over <see cref="ApiRoutes.TaxYear"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<ITaxYearService>]
public sealed class TaxYearApiClient : ITaxYearService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public TaxYearApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<TaxYearSummary> GetTaxYearAsync(int? startYear, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(WithYear(ApiRoutes.TaxYear, startYear),
            cancellationToken);
        return await ReadAsync(response, startYear, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<TaxYearSummary> ChangeAllowancesAsync(ChangeTaxYearAllowances change, int? startYear,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            WithYear($"{ApiRoutes.TaxYear}/allowances", startYear), change, ApiJson.Options, cancellationToken);
        return await ReadAsync(response, startYear, cancellationToken);
    }

    /// <summary>
    /// <paramref name="path"/> asking for the tax year starting in <paramref name="startYear"/>, as is for the
    /// current one.
    /// </summary>
    /// <param name="path">The address.</param>
    /// <param name="startYear">The year it starts in, null for the current one.</param>
    private static string WithYear(string path, int? startYear)
    {
        if (startYear is not { } year)
        {
            return path;
        }

        return $"{path}?startYear={year.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// The tax year the API answered with.
    /// </summary>
    /// <param name="response">The API's answer.</param>
    /// <param name="startYear">The year asked for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentOutOfRangeException">That tax year hasn't started.</exception>
    private static async Task<TaxYearSummary> ReadAsync(HttpResponseMessage response, int? startYear,
        CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new ArgumentOutOfRangeException(nameof(startYear), startYear, "That tax year hasn't started.");
        }

        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<TaxYearSummary>(cancellationToken);
    }
}
