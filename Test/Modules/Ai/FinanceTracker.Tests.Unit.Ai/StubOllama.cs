using System.Net;
using System.Text;
using FinanceTracker.Ai.Providers.Ollama;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// Answers as an Ollama server would, with what a test gives each path, and keeps what was sent.
/// </summary>
public sealed class StubOllama : HttpMessageHandler
{
    private readonly Dictionary<string, Func<string, HttpResponseMessage>> _answers = [];

    /// <summary>
    /// The body of each request, in order.
    /// </summary>
    public List<string> Requests { get; } = [];

    /// <summary>
    /// Thrown instead of answering, null to answer.
    /// </summary>
    public Exception? Failure { get; set; }

    public void Answer(string path, string json, HttpStatusCode status = HttpStatusCode.OK) =>
        _answers[path] = _ => new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    /// <summary>
    /// The provider, talking to this.
    /// </summary>
    public OllamaProvider Provider(int contextLength = OllamaSettings.DefaultContextLength)
    {
        Uri endpoint = new("http://ollama.example.test:11434/");
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();

        factory.CreateClient(OllamaProvider.ClientName)
            .Returns(_ => new HttpClient(this, disposeHandler: false) { BaseAddress = endpoint });

        return new OllamaProvider(factory, new OllamaSettings(endpoint, contextLength),
            NullLogger<OllamaProvider>.Instance);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        string body = string.Empty;

        if (request.Content is not null)
        {
            body = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        Requests.Add(body);

        return _answers[request.RequestUri!.AbsolutePath](body);
    }
}
