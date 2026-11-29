#if FINTRACK_AI
using System.Text.Json;
using System.Text.RegularExpressions;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace FinanceTracker.Tests.Integration.Ai;

/// <summary>
/// An in process stand in for an Ollama server, the app under test is pointed at it through the fixture. It has two
/// models that can call tools and one that can't.
/// </summary>
public sealed class FakeOllama : IDisposable
{
    public const string SmallModel = "qwen3:4b";
    public const string BigModel = "qwen3:8b";
    public const string ModelWithoutTools = "gemma:2b";

    private readonly WireMockServer _server = WireMockServer.Start();

    public FakeOllama()
    {
        _server.Given(Request.Create().WithPath("/api/tags").UsingGet())
            .RespondWith(Json(new
            {
                models = new[]
                {
                    Model(SmallModel, 2_500_000_000, "4.0B"),
                    Model(BigModel, 5_200_000_000, "8.2B"),
                    Model(ModelWithoutTools, 1_700_000_000, "3B")
                }
            }));

        AnswerShow(SmallModel, "completion", "tools");
        AnswerShow(BigModel, "completion", "tools");
        AnswerShow(ModelWithoutTools, "completion");
    }

    /// <summary>
    /// Its address, the app's <c>OLLAMA_ENDPOINT</c>.
    /// </summary>
    public string Address => _server.Url!;

    public void Dispose() => _server.Stop();

    private void AnswerShow(string model, params string[] capabilities) =>
        _server.Given(Request.Create().WithPath("/api/show").UsingPost()
                .WithBody(new RegexMatcher($"\"model\":\"{Regex.Escape(model)}\"")))
            .RespondWith(Json(new { details = new { }, model_info = new { }, capabilities }));

    private static object Model(string name, long size, string parameterSize) => new
    {
        name,
        model = name,
        size,
        digest = name,
        modified_at = "2026-11-01T00:00:00Z",
        details = new { parameter_size = parameterSize }
    };

    private static IResponseBuilder Json(object body) =>
        Response.Create()
            .WithStatusCode(200)
            .WithHeader("Content-Type", "application/json")
            .WithBody(JsonSerializer.Serialize(body));
}
#endif
