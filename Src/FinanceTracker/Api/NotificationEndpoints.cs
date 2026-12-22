using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Notifications;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the notification API.
/// </summary>
public static class NotificationEndpoints
{
    /// <summary>
    /// How many notifications the API gives when not asked for a number.
    /// </summary>
    private const int DefaultTake = 50;

    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="INotificationsService"/> at <see cref="ApiRoutes.Notifications"/>. Marking one that doesn't
        /// exist or isn't the user's answers 404. A test email when there's no mail server or confirmed address, or a
        /// webhook test or new secret without a webhook, 409.
        /// </summary>
        public RouteGroupBuilder MapNotificationEndpoints()
        {
            RouteGroupBuilder notifications = api.MapGroup(ApiRoutes.Notifications);

            notifications.MapGet("", (INotificationsService service, CancellationToken cancellationToken,
                    int? take) =>
                service.GetNotificationsAsync(take ?? DefaultTake, cancellationToken));

            notifications.MapGet("unread", async Task<Ok<int>> (INotificationsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetUnreadCountAsync(cancellationToken)));

            notifications.MapPost("{id:guid}/read", (Guid id, INotificationsService service,
                    CancellationToken cancellationToken) => service.MarkReadAsync(id, cancellationToken))
                .NotFoundWhenNone();

            notifications.MapPost("read", async Task<NoContent> (INotificationsService service,
                CancellationToken cancellationToken) =>
            {
                await service.MarkAllReadAsync(cancellationToken);
                return TypedResults.NoContent();
            });

            notifications.MapGet("settings", async Task<Ok<NotificationSettings>> (INotificationsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetSettingsAsync(cancellationToken)));

            notifications.MapPut("settings", async Task<Ok<NotificationSettings>> (
                    ChangeNotificationSettings request, INotificationsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ChangeSettingsAsync(request, cancellationToken)));

            notifications.MapPut("settings/alerts", async Task<Ok<NotificationSettings>> (
                        ChangeAlertSettings request, INotificationsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ChangeAlertsAsync(request, cancellationToken)))
                .Validated<ChangeAlertSettings>();

            notifications.MapPost("settings/test-email", (INotificationsService service,
                    CancellationToken cancellationToken) => service.SendTestEmailAsync(cancellationToken))
                .ConflictWhenNone();

            // Setting answers 200 with the refusal when this FinTrack won't post there, see WebhookChange
            notifications.MapPut("settings/webhook", async Task<Ok<WebhookChange>> (SetWebhook request,
                        INotificationsService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.SetWebhookAsync(request, cancellationToken)))
                .Validated<SetWebhook>();

            notifications.MapDelete("settings/webhook", async Task<Ok<NotificationSettings>> (
                    INotificationsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.RemoveWebhookAsync(cancellationToken)));

            notifications.MapPost("settings/webhook/secret", (INotificationsService service,
                    CancellationToken cancellationToken) => service.ReplaceWebhookSecretAsync(cancellationToken))
                .ConflictWhenNone();

            notifications.MapPost("settings/webhook/test", (INotificationsService service,
                    CancellationToken cancellationToken) => service.SendTestWebhookAsync(cancellationToken))
                .ConflictWhenNone();

#if DEBUG

            // The Debug page's test notifications, debug builds only
            notifications.MapPost("test", async Task<Ok<int>> (NotificationKind? kind,
                    INotificationsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.SendTestNotificationsAsync(kind, cancellationToken)));

            notifications.MapDelete("test", async Task<Ok<int>> (INotificationsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.RemoveTestNotificationsAsync(cancellationToken)));

#endif

            return api;
        }
    }
}
