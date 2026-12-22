using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the open banking API.
/// </summary>
public static class OpenBankingEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IOpenBankingService"/> at <see cref="ApiRoutes.OpenBanking"/>. Connecting banks, renewing,
        /// pausing and removing them, syncing stays with the background jobs.
        /// </summary>
        public RouteGroupBuilder MapOpenBankingEndpoints()
        {
            RouteGroupBuilder openBanking = api.MapGroup(ApiRoutes.OpenBanking);

            openBanking.MapGet("providers", (IOpenBankingService service, CancellationToken cancellationToken) =>
                service.GetOpenBankingProvidersForClientAsync(cancellationToken));

            openBanking.MapPost("auth-url", async Task<Ok<string>> (ProviderSetupUrl request,
                    IOpenBankingService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.BuildAuthUrlAsync(request, cancellationToken)));

            openBanking.MapPost("connections", async Task<Ok<bool>> (AddVendor request, IOpenBankingService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.AddVendorViaAccessCodeAsync(request, cancellationToken)));

            openBanking.MapGet("connections", (IOpenBankingService service, CancellationToken cancellationToken) =>
                service.GetConnectionsAsync(cancellationToken));

            openBanking.MapPost("connections/{id:guid}/authorisations/{aggregator}/renewal-url",
                async Task<Ok<string>> (Guid id, OpenBankingAggregator aggregator, IOpenBankingService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.GetRenewalUrlAsync(id, aggregator, cancellationToken)));

            openBanking.MapPut("connections/{id:guid}/sync", async Task<NoContent> (Guid id,
                ChangeConnectionSync request, IOpenBankingService service, CancellationToken cancellationToken) =>
            {
                await service.ChangeSyncAsync(id, request, cancellationToken);
                return TypedResults.NoContent();
            });

            openBanking.MapDelete("connections/{id:guid}", async Task<Ok<BankConnectionRemoved>> (Guid id,
                    IOpenBankingService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.RemoveConnectionAsync(id, cancellationToken)));

#if DEBUG

            // The Debug page's consent states, debug builds only
            openBanking.MapPut("connections/{id:guid}/test-consent-end", async Task<NoContent> (Guid id,
                MoveTestConsentEnd request, IOpenBankingService service, CancellationToken cancellationToken) =>
            {
                await service.MoveTestConsentEndAsync(id, request, cancellationToken);
                return TypedResults.NoContent();
            });

#endif

            return api;
        }
    }
}
