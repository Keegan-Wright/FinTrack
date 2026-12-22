using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.Notifications.Webhooks;

/// <summary>
/// <see cref="IWebhookSender"/> over the app's client factory, a fresh client each post from the
/// <see cref="ClientName"/> client. That client goes through <see cref="WebhookHttp"/>'s handler and doesn't retry, as
/// a retry would keep a test from the page waiting and the receiver may not expect a repeat, see
/// <c>AddWebhookClient</c>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IWebhookSender>]
public sealed class WebhookSender : IWebhookSender
{
    /// <summary>
    /// The factory's client for webhooks.
    /// </summary>
    public const string ClientName = "webhooks";

    /// <summary>
    /// The header with the event, notification or test.
    /// </summary>
    public const string EventHeader = "X-FinTrack-Event";
    /// <summary>
    /// The header with the notification's id.
    /// </summary>
    public const string DeliveryHeader = "X-FinTrack-Delivery";
    /// <summary>
    /// The header with when it was sent, in Unix seconds, which the signature covers.
    /// </summary>
    public const string TimestampHeader = "X-FinTrack-Timestamp";
    /// <summary>
    /// The header with the signature, <c>sha256={lowercase hex}</c>.
    /// </summary>
    public const string SignatureHeader = "X-FinTrack-Signature";

    /// <summary>
    /// How long to wait for the webhook to answer, short enough that a test from the Notifications page doesn't hang.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    /// <param name="timeProvider">The clock.</param>
    public WebhookSender(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task SendAsync(string url, string secret, WebhookPayload payload,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);

        byte[] body = JsonSerializer.SerializeToUtf8Bytes(payload, WebhookPayload.JsonOptions);
        long timestamp = _timeProvider.GetUtcNow().ToUnixTimeSeconds();

        using HttpRequestMessage request = new(HttpMethod.Post, url);
        request.Content = new ByteArrayContent(body);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        request.Headers.UserAgent.ParseAdd("FinTrack-Webhook/1");
        request.Headers.Add(EventHeader, payload.Event);
        request.Headers.Add(DeliveryHeader, payload.Id.ToString());
        request.Headers.Add(TimestampHeader, timestamp.ToString(CultureInfo.InvariantCulture));
        request.Headers.Add(SignatureHeader, WebhookSignature.Sign(secret, timestamp, body));

        using HttpClient client = _httpClientFactory.CreateClient(ClientName);
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new WebhookRejectedException(response.StatusCode);
        }
    }
}
