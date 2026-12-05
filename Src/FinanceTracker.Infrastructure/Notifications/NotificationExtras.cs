using System.Text.Json;
using FinanceTracker.Emails;
using FinanceTracker.Infrastructure.Notifications.Email;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// More than a title and message, for a notification that carries figures, e.g. a monthly review. Only used as it's
/// sent, none of it is kept with the notification.
/// </summary>
public sealed record NotificationExtras
{
    /// <summary>
    /// Figures the email lists under the message.
    /// </summary>
    public IReadOnlyList<EmailFigure> Figures { get; init; } = [];

    /// <summary>
    /// Files sent with the email.
    /// </summary>
    public IReadOnlyList<MailAttachment> Attachments { get; init; } = [];

    /// <summary>
    /// What the webhook's body carries as <c>data</c>, for whatever reads it to use, null for nothing.
    /// </summary>
    public JsonElement? Data { get; init; }
}
