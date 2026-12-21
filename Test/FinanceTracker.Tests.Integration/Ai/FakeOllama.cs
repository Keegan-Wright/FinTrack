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

    /// <summary>
    /// Asked this, it calls the debts tool then answers <see cref="DebtsAnswer"/>.
    /// </summary>
    public const string DebtsQuestion = "How much do I owe?";

    public const string DebtsAnswer = "You owe **nothing** at all.";

    /// <summary>
    /// Asked this, it calls the totals tool then answers <see cref="TotalsAnswer"/>.
    /// </summary>
    public const string TotalsQuestion = "How much on eating out?";

    /// <summary>
    /// A zero, which a new user's data has, and an amount it doesn't.
    /// </summary>
    public const string TotalsAnswer = "You spent £0.00, usually £9.99.";

    /// <summary>
    /// Asked this, it makes up a tag then answers <see cref="MadeUpTagAnswer"/>.
    /// </summary>
    public const string MadeUpTagQuestion = "How much on made up things?";

    public const string MadeUpTagAnswer = "There's no tag for that.";

    /// <summary>
    /// Asked this, it takes far too long.
    /// </summary>
    public const string SlowQuestion = "Take your time";

    /// <summary>
    /// Asked this, it thinks out loud a little at a time for far too long, as a real model does before it answers.
    /// </summary>
    public const string ThinkingQuestion = "Think about it";

    /// <summary>
    /// Asked this, it fails.
    /// </summary>
    public const string BrokenQuestion = "Break please";

    /// <summary>
    /// What it answers anything else, with everything an answer mustn't be able to do.
    /// </summary>
    public const string OtherAnswer =
        "Look ![stolen](https://evil.example.test/pixel.png) [here](https://evil.example.test) <img src='x'>.";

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
        AnswerShow(BigModel, "completion", "tools", "thinking");
        AnswerShow(ModelWithoutTools, "completion");

        // The first that matches by priority, then any other question
        AnswerChat(1, Chat().WithBody(new RegexMatcher(Regex.Escape(SlowQuestion))), AnswerLine("Too late"))
            .WithDelay(TimeSpan.FromSeconds(30));

        _server.Given(Chat().WithBody(new RegexMatcher(Regex.Escape(ThinkingQuestion))))
            .AtPriority(1)
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/x-ndjson")
                .WithSseBody(static async (_, body) =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        body.Write($"{ThinkingLine()}\n");
                        await Task.Delay(100);
                    }

                    // Never closed, every request is given the same one
                }));

        _server.Given(Chat().WithBody(new RegexMatcher(Regex.Escape(BrokenQuestion))))
            .AtPriority(1)
            .RespondWith(Response.Create().WithStatusCode(500).WithBody("{\"error\":\"broken\"}"));

        AnswerChat(1, Chat().WithBody(new RegexMatcher($"{Regex.Escape(TotalsQuestion)}.*\"role\":\"tool\"")),
            AnswerLine(TotalsAnswer));

        AnswerChat(2, Chat().WithBody(new RegexMatcher(Regex.Escape(TotalsQuestion))),
            ToolCallLine("get_totals", new { to = "2026-11-29" }));

        AnswerChat(1, Chat().WithBody(new RegexMatcher($"{Regex.Escape(MadeUpTagQuestion)}.*\"role\":\"tool\"")),
            AnswerLine(MadeUpTagAnswer));

        AnswerChat(2, Chat().WithBody(new RegexMatcher(Regex.Escape(MadeUpTagQuestion))),
            ToolCallLine("get_totals", new { tags = new[] { "Made Up" } }));

        AnswerChat(2, Chat().WithBody(new RegexMatcher("\"role\":\"tool\"")), AnswerLine(DebtsAnswer));

        AnswerChat(3, Chat().WithBody(new RegexMatcher(Regex.Escape(DebtsQuestion))),
            ToolCallLine("get_debts", new { }));

        AnswerChat(4, Chat(), AnswerLine(OtherAnswer));
    }

    /// <summary>
    /// Its address, the app's <c>OLLAMA_ENDPOINT</c>.
    /// </summary>
    public string Address => _server.Url!;

    /// <summary>
    /// Answers a question with a tool call, then in words.
    /// </summary>
    /// <param name="question">The question, unlike any other it's asked.</param>
    /// <param name="tool">The tool it calls.</param>
    /// <param name="arguments">What it gives the tool.</param>
    /// <param name="answer">What it says after.</param>
    public void AnswerWithTool(string question, string tool, object arguments, string answer)
    {
        AnswerChat(1, Chat().WithBody(new RegexMatcher($"{Regex.Escape(question)}.*\"role\":\"tool\"")),
            AnswerLine(answer));

        AnswerChat(2, Chat().WithBody(new RegexMatcher(Regex.Escape(question))), ToolCallLine(tool, arguments));
    }

    public void Dispose() => _server.Stop();

    private void AnswerShow(string model, params string[] capabilities) =>
        _server.Given(Request.Create().WithPath("/api/show").UsingPost()
                .WithBody(new RegexMatcher($"\"model\":\"{Regex.Escape(model)}\"")))
            .RespondWith(Json(new { details = new { }, model_info = new { }, capabilities }));

    private static IRequestBuilder Chat() => Request.Create().WithPath("/api/chat").UsingPost();

    /// <summary>
    /// Answers a chat with <paramref name="line"/>, as Ollama does, a line of JSON for each part.
    /// </summary>
    private IResponseBuilder AnswerChat(int priority, IRequestBuilder request, string line)
    {
        IResponseBuilder response = Response.Create()
            .WithStatusCode(200)
            .WithHeader("Content-Type", "application/x-ndjson")
            .WithBody($"{line}\n");

        _server.Given(request).AtPriority(priority).RespondWith(response);

        return response;
    }

    private static string AnswerLine(string text) => Line(new { role = "assistant", content = text });

    private static string ThinkingLine() => JsonSerializer.Serialize(new
    {
        model = BigModel,
        created_at = "2026-11-01T00:00:00Z",
        message = new { role = "assistant", content = string.Empty, thinking = "hmm " },
        done = false
    });

    private static string ToolCallLine(string tool, object arguments) => Line(new
    {
        role = "assistant",
        content = string.Empty,
        tool_calls = new[] { new { function = new { name = tool, arguments } } }
    });

    private static string Line(object message) => JsonSerializer.Serialize(new
    {
        model = BigModel,
        created_at = "2026-11-01T00:00:00Z",
        message,
        done = true,
        done_reason = "stop",
        prompt_eval_count = 10,
        eval_count = 5
    });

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
