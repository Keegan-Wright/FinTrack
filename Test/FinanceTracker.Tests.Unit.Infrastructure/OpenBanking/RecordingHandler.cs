namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking;

/// <summary>
/// Answers each request with <paramref name="respond"/>, keeping the requests.
/// </summary>
internal sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);

        return Task.FromResult(respond(request));
    }
}
