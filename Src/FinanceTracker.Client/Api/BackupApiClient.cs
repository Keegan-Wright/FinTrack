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
    public Task BackUpNowAsync(CancellationToken cancellationToken) =>
        PostAsync("run", "RunScheduledBackupAsync", cancellationToken);

    /// <inheritdoc/>
    public Task CheckNowAsync(CancellationToken cancellationToken) =>
        PostAsync("check", "CheckScheduledBackupAsync", cancellationToken);

    /// <summary>
    /// Queues a backup job straight away.
    /// </summary>
    /// <param name="route">Its route under <see cref="ApiRoutes.Backups"/>.</param>
    /// <param name="function">The job, for the exception when it's already running.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task PostAsync(string route, string function, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsync($"{ApiRoutes.Backups}/{route}", content: null,
            cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new JobAlreadyRunningException(function);
        }

        await response.EnsureFoundAsync(cancellationToken);
    }
}
