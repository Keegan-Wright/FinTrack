using System.Globalization;
using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IDebtsService"/> over <see cref="ApiRoutes.Debts"/>. The API's 404s come back as the
/// <see cref="InvalidOperationException"/> the interface documents, and its 400 for a forecast payment that isn't more
/// than 0 as the <see cref="ArgumentOutOfRangeException"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IDebtsService>]
public sealed class DebtsApiClient : IDebtsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public DebtsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<Debt> GetDebtsAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<Debt>(ApiRoutes.Debts, cancellationToken);

    /// <inheritdoc/>
    public async Task<DebtDetail> GetDebtAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Debts}/{id}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<DebtDetail>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Debt> AddDebtAsync(SaveDebt debt, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(ApiRoutes.Debts, debt, ApiJson.Options,
            cancellationToken);

        await response.EnsureNameFreeAsync(NameTakenException.Debt, debt.Name, cancellationToken);

        return await response.ReadRequiredJsonAsync<Debt>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Debt> UpdateDebtAsync(Guid id, SaveDebt debt, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync($"{ApiRoutes.Debts}/{id}", debt, ApiJson.Options, cancellationToken);

        await response.EnsureNameFreeAsync(NameTakenException.Debt, debt.Name, cancellationToken);

        return await response.ReadRequiredJsonAsync<Debt>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteDebtAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{ApiRoutes.Debts}/{id}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DebtForecast> ForecastAsync(Guid id, decimal monthlyPayment, decimal oneOffPayment,
        CancellationToken cancellationToken)
    {
        string payment = monthlyPayment.ToString(CultureInfo.InvariantCulture);
        string oneOff = oneOffPayment.ToString(CultureInfo.InvariantCulture);

        using HttpResponseMessage response = await _http.GetAsync(
            $"{ApiRoutes.Debts}/{id}/forecast?monthlyPayment={payment}&oneOffPayment={oneOff}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentOutOfRangeException(nameof(monthlyPayment), monthlyPayment,
                "The monthly payment must be more than 0, and the one-off payment can't be below 0.");
        }

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<DebtForecast>(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<DebtPayoffPlan> GetPayoffPlanAsync(DebtPayoffSettings? tryOut,
        CancellationToken cancellationToken) =>
        GetPayoffPlanAsync(tryOut, ignoreView: false, cancellationToken);

    /// <inheritdoc/>
    public async Task<DebtPayoffPlan> GetPayoffPlanAsync(DebtPayoffSettings? tryOut, bool ignoreView,
        CancellationToken cancellationToken)
    {
        if (tryOut is null)
        {
            using HttpResponseMessage saved =
                await _http.GetAsync($"{ApiRoutes.Debts}/plan?ignoreView={ignoreView}", cancellationToken);

            saved.EnsureSuccessStatusCode();

            return await saved.ReadRequiredJsonAsync<DebtPayoffPlan>(cancellationToken);
        }

        using HttpResponseMessage response = await _http.PostAsJsonAsync(
            $"{ApiRoutes.Debts}/plan/try?ignoreView={ignoreView}", tryOut, ApiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<DebtPayoffPlan>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DebtPayoffPlan> SavePayoffSettingsAsync(DebtPayoffSettings settings,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Debts}/plan", settings,
            ApiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<DebtPayoffPlan>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Transaction> PayDebtAsync(Guid transactionId, PayDebt payment,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync($"{ApiRoutes.Debts}/payments/{transactionId}", payment, ApiJson.Options,
                cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<Transaction>(cancellationToken);
    }
}
