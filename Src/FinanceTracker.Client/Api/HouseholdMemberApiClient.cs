using System.Net.Http.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using HouseholdMember = FinanceTracker.Contracts.HouseholdMember.HouseholdMember;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IHouseholdMemberService"/> over <see cref="ApiRoutes.HouseholdMembers"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IHouseholdMemberService>]
public sealed class HouseholdMemberApiClient : IHouseholdMemberService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public HouseholdMemberApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<HouseholdMember> GetHouseholdMembersAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<HouseholdMember>(ApiRoutes.HouseholdMembers, cancellationToken);

    /// <inheritdoc/>
    public async Task<HouseholdMember> AddHouseholdMemberAsync(AddHouseholdMember categoryToAdd,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PostAsJsonAsync(ApiRoutes.HouseholdMembers, categoryToAdd, ApiJson.Options, cancellationToken);
        await response.EnsureNameFreeAsync(NameTakenException.Person,
            $"{categoryToAdd.FirstName} {categoryToAdd.LastName}", cancellationToken);
        return await response.ReadRequiredJsonAsync<HouseholdMember>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<HouseholdMember> UpdateHouseholdMemberAsync(Guid id, UpdateHouseholdMember request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync($"{ApiRoutes.HouseholdMembers}/{id}", request, ApiJson.Options,
                cancellationToken);
        await response.EnsureNameFreeAsync(NameTakenException.Person, $"{request.FirstName} {request.LastName}",
            cancellationToken);
        return await response.ReadRequiredJsonAsync<HouseholdMember>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<HouseholdIncome> GetHouseholdIncomeAsync(CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<HouseholdIncome>($"{ApiRoutes.HouseholdMembers}/income", ApiJson.Options,
            cancellationToken)
        ?? throw new InvalidOperationException("The API gave no household income.");

    /// <inheritdoc/>
    public async Task<HouseholdMember> UpdateOwnIncomeAsync(UpdateOwnIncome request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.HouseholdMembers}/you/income", request, ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<HouseholdMember>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<HouseholdMemberRecognitionSaved> UpdateRecognitionAsync(Guid id,
        UpdateHouseholdMemberRecognition request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.HouseholdMembers}/{id}/recognition", request, ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<HouseholdMemberRecognitionSaved>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<HouseholdMember> LinkHouseholdMemberAsync(Guid id, LinkHouseholdMember request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.HouseholdMembers}/{id}/link",
            request, ApiJson.Options, cancellationToken);
        // The name that clashes is the linked person's, which the page knows
        await response.EnsureNameFreeAsync(NameTakenException.Person, "that person", cancellationToken);
        return await response.ReadRequiredJsonAsync<HouseholdMember>(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> DeleteHouseholdMemberAsync(Guid id, CancellationToken cancellationToken) =>
        _http.DeleteIfFoundAsync($"{ApiRoutes.HouseholdMembers}/{id}", cancellationToken);
}
