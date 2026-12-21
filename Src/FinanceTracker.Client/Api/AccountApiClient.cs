using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IAccountService"/> over <see cref="ApiRoutes.Accounts"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IAccountService>]
public sealed class AccountApiClient : IAccountService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public AccountApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<AccountAndTransactions> GetAccountsAndMostRecentTransactionsAsync(
        int transactionsToReturn, CancellationToken cancellationToken) =>
        _http.GetStreamAsync<AccountAndTransactions>($"{ApiRoutes.Accounts}?transactions={transactionsToReturn}",
            cancellationToken);

    /// <inheritdoc/>
    public async Task ChangeSavingsAsync(Guid accountId, ChangeAccountSavings request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Accounts}/{accountId}/savings",
            request, ApiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();
    }

    /// <inheritdoc/>
    public async Task ChangeIsaAsync(Guid accountId, ChangeAccountIsa request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Accounts}/{accountId}/isa",
            request, ApiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
