using System.Globalization;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IExportsService"/> over <see cref="ApiRoutes.Exports"/>, copying the file the API streams.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IExportsService>]
public sealed class ExportsApiClient : IExportsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public ExportsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task WriteTransactionsCsvAsync(FilterTransactions filter, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Exports}/transactions", filter,
            ApiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteBackupAsync(ExportBackup backup, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpRequestMessage request = new(HttpMethod.Post, $"{ApiRoutes.Exports}/backup")
        {
            Content = JsonContent.Create(backup, options: ApiJson.Options)
        };

        using HttpResponseMessage response =
            await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<AppExportSummary> GetAppExportSummaryAsync(OtherApp app, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.GetAsync($"{ApiRoutes.Exports}/app/{app}/summary", cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<AppExportSummary>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteAppExportAsync(OtherApp app, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Exports}/app/{app}",
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<PayPeriod>> GetStatementPeriodsAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.GetAsync($"{ApiRoutes.Exports}/statement/periods", cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<List<PayPeriod>>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteStatementAsync(int year, int month, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Exports}/statement/{year}/{month}",
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteReviewAsync(int year, int month, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Exports}/review/{year}/{month}",
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteNetWorthAsync(DateOnly? from, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        string address = $"{ApiRoutes.Exports}/net-worth";

        if (from is { } day)
        {
            address += $"?from={day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        }

        using HttpResponseMessage response = await _http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteProjectionAsync(ProjectionWhatIf whatIf, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(whatIf);
        ArgumentNullException.ThrowIfNull(destination);

        string address = string.Create(CultureInfo.InvariantCulture, $"{ApiRoutes.Exports}/projection" +
            $"?extraMonthlySaving={whatIf.ExtraMonthlySaving}&yearsLater={whatIf.YearsLater}");

        using HttpResponseMessage response = await _http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteYearReviewAsync(int year, bool taxYear, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        string address = string.Create(CultureInfo.InvariantCulture,
            $"{ApiRoutes.Exports}/year-review/{year}?taxYear={(taxYear ? "true" : "false")}");

        using HttpResponseMessage response = await _http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteReportAsync(ExportReport report, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Exports}/report", report,
            ApiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<EmergencyPack> GetEmergencyPackAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Exports}/pack", cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<EmergencyPack>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<EmergencyPack> SaveEmergencyPackAsync(SaveEmergencyPack pack, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Exports}/pack", pack,
            ApiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<EmergencyPack>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteEmergencyPackAsync(ExportEmergencyPack pack, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpRequestMessage request = new(HttpMethod.Post, $"{ApiRoutes.Exports}/pack/download")
        {
            Content = JsonContent.Create(pack, options: ApiJson.Options)
        };

        using HttpResponseMessage response =
            await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, cancellationToken);
    }
}
