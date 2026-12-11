using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Automation;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IBackupService"/> over <see cref="ApiRoutes.Backups"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IBackupService>]
public sealed class BackupApiClient : IBackupService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public BackupApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<BackupStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(ApiRoutes.Backups, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<BackupStatus>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task SaveSettingsAsync(SaveBackupSettings request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Backups}/settings", request,
            ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task BackUpNowAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsync($"{ApiRoutes.Backups}/run", content: null,
            cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new JobAlreadyRunningException("RunScheduledBackupAsync");
        }

        await response.EnsureFoundAsync(cancellationToken);
    }
}
