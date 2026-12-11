using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Auth;
using FinanceTracker.Contracts.Automation;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the scheduled backups API.
/// </summary>
public static class BackupEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IBackupService"/> at <see cref="ApiRoutes.Backups"/>, admins only as a backup holds every user's
        /// data.
        /// </summary>
        public RouteGroupBuilder MapBackupEndpoints()
        {
            RouteGroupBuilder backups = api.MapGroup(ApiRoutes.Backups)
                .RequireAuthorization(policy => policy.RequireRole(FinTrackRoles.Admin));

            backups.MapGet(string.Empty, (IBackupService service, CancellationToken cancellationToken) =>
                service.GetStatusAsync(cancellationToken));

            // 422 when backups are off, no password is saved and none was given, or the saved settings were refused
            backups.MapPut("settings", async Task<Results<NoContent, ProblemHttpResult>> (SaveBackupSettings request,
                    IBackupService service, CancellationToken cancellationToken) =>
                {
                    try
                    {
                        await service.SaveSettingsAsync(request, cancellationToken);
                    }
                    catch (InvalidOperationException ex)
                    {
                        return TypedResults.Problem(ex.Message,
                            statusCode: StatusCodes.Status422UnprocessableEntity);
                    }

                    return TypedResults.NoContent();
                })
                .Validated<SaveBackupSettings>();

            // Queues a backup now on top of the schedule, unless one is going
            backups.MapPost("run", async Task<Results<Accepted, ProblemHttpResult>> (IBackupService service,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    await service.BackUpNowAsync(cancellationToken);
                }
                catch (JobAlreadyRunningException ex)
                {
                    return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
                }
                catch (InvalidOperationException ex)
                {
                    return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                return TypedResults.Accepted((string?)null);
            });

            // Queues a check of the newest backup now on top of the weekly one, unless one is going
            backups.MapPost("check", async Task<Results<Accepted, ProblemHttpResult>> (IBackupService service,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    await service.CheckNowAsync(cancellationToken);
                }
                catch (JobAlreadyRunningException ex)
                {
                    return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
                }
                catch (InvalidOperationException ex)
                {
                    return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                return TypedResults.Accepted((string?)null);
            });

            return api;
        }
    }
}
