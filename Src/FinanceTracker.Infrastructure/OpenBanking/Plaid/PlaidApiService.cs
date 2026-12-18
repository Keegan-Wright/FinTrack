using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.Plaid;

/// <inheritdoc cref="IPlaidApiService"/>
/// <remarks>Every call is a POST, sent with the client id and secret in Plaid's headers.</remarks>
[InjectionCategory(InjectionCategoryType.External, ServiceDestinationType.Server)]
[Scoped<IPlaidApiService>]
public sealed class PlaidApiService : IPlaidApiService
{
    /// <summary>
    /// Named <see cref="HttpClient"/> registered for Plaid's API.
    /// </summary>
    public const string HttpClientName = "PlaidClient";

    /// <summary>
    /// The version of Plaid's API the shapes are for, pinned so a change to the dashboard's default doesn't change
    /// them.
    /// </summary>
    public const string ApiVersion = "2020-09-14";

    /// <summary>
    /// The most transactions Plaid gives in a page.
    /// </summary>
    private const int TransactionPageSize = 500;

    /// <summary>
    /// The most pages of transactions read in one go, so a total that keeps growing can't keep a sync going forever.
    /// </summary>
    private const int MaxTransactionPages = 100;

    /// <summary>
    /// Plaid's JSON is snake case.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly PlaidConfiguration _plaidConfiguration;
    private readonly IHttpClientFactory _httpClientFactory;

    /// <param name="plaidConfiguration">Plaid's settings.</param>
    /// <param name="httpClientFactory">Makes the API's client.</param>
    public PlaidApiService(PlaidConfiguration plaidConfiguration, IHttpClientFactory httpClientFactory)
    {
        _plaidConfiguration = plaidConfiguration;
        _httpClientFactory = httpClientFactory;
    }

    /// <inheritdoc/>
    public async Task<PlaidLinkToken> CreateLinkTokenAsync(PlaidLinkTokenRequest request,
        CancellationToken cancellationToken) =>
        await PostAsync<PlaidLinkTokenRequest, PlaidLinkToken>("link/token/create", request, "link",
            cancellationToken);

    /// <inheritdoc/>
    public async Task<PlaidLinkTokenDetails> GetLinkTokenAsync(string linkToken,
        CancellationToken cancellationToken) =>
        await PostAsync<PlaidLinkTokenLookup, PlaidLinkTokenDetails>("link/token/get",
            new PlaidLinkTokenLookup { LinkToken = linkToken }, "link", cancellationToken);

    /// <inheritdoc/>
    public async Task<PlaidPublicTokenExchange> ExchangePublicTokenAsync(string publicToken,
        CancellationToken cancellationToken) =>
        await PostAsync<PlaidPublicTokenExchangeRequest, PlaidPublicTokenExchange>("item/public_token/exchange",
            new PlaidPublicTokenExchangeRequest { PublicToken = publicToken }, "token exchange", cancellationToken);

    /// <inheritdoc/>
    public async Task<PlaidItem> GetItemAsync(string accessToken, CancellationToken cancellationToken)
    {
        PlaidItemDetails details = await PostAsync<PlaidAccessTokenRequest, PlaidItemDetails>("item/get",
            new PlaidAccessTokenRequest { AccessToken = accessToken }, "connection", cancellationToken);

        return details.Item;
    }

    /// <inheritdoc/>
    public async Task RemoveItemAsync(string accessToken, CancellationToken cancellationToken)
    {
        using HttpClient httpClient = BuildHttpClient();
        using HttpResponseMessage response = await httpClient.PostAsJsonAsync("item/remove",
            new PlaidAccessTokenRequest { AccessToken = accessToken }, SerializerOptions, cancellationToken);

        await EnsureSuccessAsync(response, "connection removal", cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<PlaidInstitution> GetInstitutionAsync(string institutionId,
        CancellationToken cancellationToken)
    {
        PlaidInstitutionDetails details = await PostAsync<PlaidInstitutionRequest, PlaidInstitutionDetails>(
            "institutions/get_by_id",
            new PlaidInstitutionRequest
            {
                InstitutionId = institutionId,
                CountryCodes = _plaidConfiguration.Countries,
                Options = new PlaidInstitutionOptions { IncludeOptionalMetadata = true }
            }, "bank", cancellationToken);

        return details.Institution;
    }

    /// <inheritdoc/>
    public async Task<List<PlaidAccount>> GetAccountsAsync(string accessToken, CancellationToken cancellationToken)
    {
        PlaidAccountList accounts = await PostAsync<PlaidAccessTokenRequest, PlaidAccountList>("accounts/get",
            new PlaidAccessTokenRequest { AccessToken = accessToken }, "accounts", cancellationToken);

        return accounts.Accounts;
    }

    /// <inheritdoc/>
    public async Task<List<PlaidTransaction>> GetTransactionsAsync(string accessToken, string accountId,
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        List<PlaidTransaction> transactions = [];
        for (int page = 0; page < MaxTransactionPages; page++)
        {
            PlaidTransactionsRequest request = new()
            {
                AccessToken = accessToken,
                StartDate = from,
                EndDate = to,
                Options = new PlaidTransactionsOptions
                {
                    AccountIds = [accountId],
                    Count = TransactionPageSize,
                    Offset = transactions.Count
                }
            };

            PlaidTransactionPage transactionPage =
                await PostAsync<PlaidTransactionsRequest, PlaidTransactionPage>("transactions/get", request,
                    "transactions", cancellationToken);
            transactions.AddRange(transactionPage.Transactions);

            if (transactionPage.Transactions.Count == 0 || transactions.Count >= transactionPage.TotalTransactions)
            {
                break;
            }
        }

        return transactions;
    }

    /// <summary>
    /// Posts <paramref name="body"/> to <paramref name="path"/> on the API.
    /// </summary>
    /// <typeparam name="TBody">What's sent.</typeparam>
    /// <typeparam name="T">What comes back.</typeparam>
    /// <param name="path">Where, relative to the API.</param>
    /// <param name="body">What's sent.</param>
    /// <param name="requested">What was asked for, for the error.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<T> PostAsync<TBody, T>(string path, TBody body, string requested,
        CancellationToken cancellationToken)
    {
        using HttpClient httpClient = BuildHttpClient();
        using HttpResponseMessage response =
            await httpClient.PostAsJsonAsync(path, body, SerializerOptions, cancellationToken);

        await EnsureSuccessAsync(response, requested, cancellationToken);

        return await response.Content.ReadFromJsonAsync<T>(SerializerOptions, cancellationToken)
               ?? throw new InvalidOperationException($"Plaid sent no {requested}.");
    }

    /// <summary>
    /// A client for the API, sending the client id, secret and API version.
    /// </summary>
    /// <exception cref="InvalidOperationException">Plaid isn't set up.</exception>
    private HttpClient BuildHttpClient()
    {
        if (!_plaidConfiguration.IsConfigured)
        {
            throw new InvalidOperationException("Plaid isn't set up.");
        }

        HttpClient httpClient = _httpClientFactory.CreateClient(HttpClientName);
        httpClient.BaseAddress = _plaidConfiguration.BaseUrl;
        httpClient.DefaultRequestHeaders.Add("PLAID-CLIENT-ID", _plaidConfiguration.ClientId);
        httpClient.DefaultRequestHeaders.Add("PLAID-SECRET", _plaidConfiguration.Secret);
        httpClient.DefaultRequestHeaders.Add("Plaid-Version", ApiVersion);

        return httpClient;
    }

    /// <summary>
    /// Throws when Plaid refused the request, with its error code when it sent one.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="requested">What was asked for, for the error.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="HttpRequestException">It was refused.</exception>
    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string requested,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string reason = $"{(int)response.StatusCode} {response.ReasonPhrase}";
        PlaidError? error = await ReadErrorAsync(response, cancellationToken);
        if (!string.IsNullOrWhiteSpace(error?.ErrorCode))
        {
            reason += $", {error.ErrorCode}";
        }

        throw new HttpRequestException($"Plaid refused the {requested} request with {reason}.", null,
            response.StatusCode);
    }

    /// <summary>
    /// Why Plaid refused, null when the body doesn't say.
    /// </summary>
    /// <param name="response">The refusal.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<PlaidError?> ReadErrorAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<PlaidError>(SerializerOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            // Not JSON at all
            return null;
        }
    }
}
