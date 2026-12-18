using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

/// <inheritdoc cref="IEnableBankingApiService"/>
[InjectionCategory(InjectionCategoryType.External, ServiceDestinationType.Server)]
[Scoped<IEnableBankingApiService>]
public sealed class EnableBankingApiService : IEnableBankingApiService
{
    /// <summary>
    /// Named <see cref="HttpClient"/> registered for Enable Banking's API.
    /// </summary>
    public const string HttpClientName = "EnableBankingClient";

    /// <summary>
    /// The most pages of transactions read in one go, so a bank that keeps handing out continuation keys can't keep
    /// a sync going forever.
    /// </summary>
    private const int MaxTransactionPages = 100;

    /// <summary>
    /// Enable Banking's JSON is snake case, with amounts sent as strings.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly EnableBankingConfiguration _enableBankingConfiguration;
    private readonly IEnableBankingApplicationToken _enableBankingApplicationToken;
    private readonly IHttpClientFactory _httpClientFactory;

    /// <param name="enableBankingConfiguration">Enable Banking's settings.</param>
    /// <param name="enableBankingApplicationToken">Signs the token each request is sent with.</param>
    /// <param name="httpClientFactory">Makes the API's client.</param>
    public EnableBankingApiService(EnableBankingConfiguration enableBankingConfiguration,
        IEnableBankingApplicationToken enableBankingApplicationToken, IHttpClientFactory httpClientFactory)
    {
        _enableBankingConfiguration = enableBankingConfiguration;
        _enableBankingApplicationToken = enableBankingApplicationToken;
        _httpClientFactory = httpClientFactory;
    }

    /// <inheritdoc/>
    public async Task<List<EnableBankingBank>> GetBanksAsync(string? country, CancellationToken cancellationToken)
    {
        string path = "aspsps?psu_type=personal&service=AIS";
        if (!string.IsNullOrWhiteSpace(country))
        {
            path += $"&country={Uri.EscapeDataString(country)}";
        }

        EnableBankingBankList banks = await GetAsync<EnableBankingBankList>(path, "banks", cancellationToken);

        return banks.Aspsps;
    }

    /// <inheritdoc/>
    public async Task<EnableBankingAuthorisation> StartAuthorisationAsync(EnableBankingAuthorisationRequest request,
        CancellationToken cancellationToken) =>
        await PostAsync<EnableBankingAuthorisationRequest, EnableBankingAuthorisation>("auth", request,
            "authorisation", cancellationToken);

    /// <inheritdoc/>
    public async Task<EnableBankingSession> AuthoriseSessionAsync(string code, CancellationToken cancellationToken) =>
        await PostAsync<EnableBankingSessionRequest, EnableBankingSession>("sessions",
            new EnableBankingSessionRequest { Code = code }, "session", cancellationToken);

    /// <inheritdoc/>
    public async Task<EnableBankingSessionStatus> GetSessionAsync(string sessionId,
        CancellationToken cancellationToken) =>
        await GetAsync<EnableBankingSessionStatus>($"sessions/{Uri.EscapeDataString(sessionId)}", "session",
            cancellationToken);

    /// <inheritdoc/>
    public async Task<EnableBankingAccount> GetAccountDetailsAsync(string accountUid,
        CancellationToken cancellationToken) =>
        await GetAsync<EnableBankingAccount>($"accounts/{Uri.EscapeDataString(accountUid)}/details",
            "account details", cancellationToken);

    /// <inheritdoc/>
    public async Task<List<EnableBankingBalance>> GetBalancesAsync(string accountUid,
        CancellationToken cancellationToken)
    {
        EnableBankingBalanceList balances = await GetAsync<EnableBankingBalanceList>(
            $"accounts/{Uri.EscapeDataString(accountUid)}/balances", "balances", cancellationToken);

        return balances.Balances;
    }

    /// <inheritdoc/>
    public async Task<List<EnableBankingTransaction>> GetTransactionsAsync(string accountUid, DateOnly? from,
        CancellationToken cancellationToken)
    {
        string path = $"accounts/{Uri.EscapeDataString(accountUid)}/transactions";

        // Without a start the bank's default window would be used, the longest strategy asks for all it has
        if (from is null)
        {
            path += "?strategy=longest";
        }
        else
        {
            path += $"?date_from={from.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        }

        List<EnableBankingTransaction> transactions = [];
        string? continuationKey = null;
        for (int page = 0; page < MaxTransactionPages; page++)
        {
            string pagePath = path;
            if (continuationKey is not null)
            {
                pagePath += $"&continuation_key={Uri.EscapeDataString(continuationKey)}";
            }

            EnableBankingTransactionPage result =
                await GetAsync<EnableBankingTransactionPage>(pagePath, "transactions", cancellationToken);
            transactions.AddRange(result.Transactions);

            if (string.IsNullOrEmpty(result.ContinuationKey) || result.ContinuationKey == continuationKey)
            {
                break;
            }

            continuationKey = result.ContinuationKey;
        }

        return transactions;
    }

    /// <inheritdoc/>
    public async Task<byte[]> GetLogoAsync(string logoUri, CancellationToken cancellationToken)
    {
        using HttpClient httpClient = _httpClientFactory.CreateClient(HttpClientName);
        using HttpResponseMessage response = await httpClient.GetAsync(new Uri(logoUri), cancellationToken);
        await EnsureSuccessAsync(response, "logo", cancellationToken);

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        using HttpClient httpClient = BuildHttpClient();
        using HttpResponseMessage response =
            await httpClient.DeleteAsync($"sessions/{Uri.EscapeDataString(sessionId)}", cancellationToken);

        await EnsureSuccessAsync(response, "session removal", cancellationToken);
    }

    /// <summary>
    /// Gets <paramref name="path"/> from the API.
    /// </summary>
    /// <typeparam name="T">What comes back.</typeparam>
    /// <param name="path">Where, relative to the API.</param>
    /// <param name="requested">What was asked for, for the error.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<T> GetAsync<T>(string path, string requested, CancellationToken cancellationToken)
    {
        using HttpClient httpClient = BuildHttpClient();
        using HttpResponseMessage response = await httpClient.GetAsync(path, cancellationToken);

        return await ReadAsync<T>(response, requested, cancellationToken);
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

        return await ReadAsync<T>(response, requested, cancellationToken);
    }

    /// <summary>
    /// The answer's body, once it's known the request was accepted.
    /// </summary>
    /// <typeparam name="T">What comes back.</typeparam>
    /// <param name="response">The answer.</param>
    /// <param name="requested">What was asked for, for the error.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, string requested,
        CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, requested, cancellationToken);

        return await response.Content.ReadFromJsonAsync<T>(SerializerOptions, cancellationToken)
               ?? throw new InvalidOperationException($"Enable Banking sent no {requested}.");
    }

    /// <summary>
    /// A client for the API, sending the application's token.
    /// </summary>
    private HttpClient BuildHttpClient()
    {
        HttpClient httpClient = _httpClientFactory.CreateClient(HttpClientName);
        httpClient.BaseAddress = _enableBankingConfiguration.BaseUrl;
        httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _enableBankingApplicationToken.Current());

        return httpClient;
    }

    /// <summary>
    /// Throws when Enable Banking refused the request, with its error code when it sent one.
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
        EnableBankingError? error = await ReadErrorAsync(response, cancellationToken);
        if (!string.IsNullOrWhiteSpace(error?.Error))
        {
            reason += $", {error.Error}";
        }

        throw new HttpRequestException($"Enable Banking refused the {requested} request with {reason}.", null,
            response.StatusCode);
    }

    /// <summary>
    /// Why Enable Banking refused, null when the body doesn't say.
    /// </summary>
    /// <param name="response">The refusal.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<EnableBankingError?> ReadErrorAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<EnableBankingError>(SerializerOptions,
                cancellationToken);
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
