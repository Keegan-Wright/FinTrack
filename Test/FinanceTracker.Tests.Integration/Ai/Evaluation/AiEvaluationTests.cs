using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Client.Ai;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Integration.Ui;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// Asks models questions with known answers and writes how they did, to compare models and changes to the tools and
/// the prompt. Explicit, so it only runs when asked for, against a real Ollama with the models pulled.
/// <code>
/// FINTRACK_EVAL_OLLAMA=http://localhost:11434 FINTRACK_EVAL_MODELS=qwen3.5:9b,qwen3.5:4b \
///   dotnet test --project Test/FinanceTracker.Tests.Integration -- --treenode-filter '/*/*/AiEvaluationTests/Models_AreEvaluated'
/// </code>
/// The report is written to the repository's <c>TestResults</c>, after every answer so stopping early keeps what's done.
/// </summary>
[NotInParallel(nameof(AiModelTests))]
public class AiEvaluationTests : IntegrationTestBase
{
    private const string ReportFolder = "TestResults";

    [Test]
    [Explicit]
    public async Task Models_AreEvaluated()
    {
        // Arrange
        if (EvaluationSettings.Endpoint is null)
        {
            // Failed rather than skipped, as it's only run when asked for
            Assert.Fail($"Set {EvaluationSettings.EndpointVariable} to the Ollama to ask");
        }

        EvaluationRunner runner = await RunnerAsync(EvaluationSettings.Models);
        string folder = Path.Combine(RepositoryFolder.Root(), ReportFolder);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"ai-evaluation-{DateTime.Now:yyyyMMdd-HHmmss}.md");

        // Act
        List<EvaluationResult> results = [];
        await foreach (EvaluationResult result in runner.RunAsync(EvaluationSettings.Models, EvaluationQuestions.All,
                           EvaluationSettings.Repeats))
        {
            results.Add(result);
            await File.WriteAllTextAsync(path, EvaluationReport.Write(results, Thinking));
        }

        // Assert, only that every question was asked, how the models did is for the report
        await Assert.That(results).Count().IsEqualTo(
            EvaluationSettings.Models.Count * EvaluationQuestions.All.Sum(static x => 1 + x.FollowUps.Length) *
            EvaluationSettings.Repeats);
    }

    [Test]
    [Category("AiModule")]
    public async Task Runner_AgainstTheStandIn_ScoresAndReportsEachAnswer()
    {
        if (EvaluationSettings.Endpoint is not null)
        {
            Skip.Test("The app asks a real Ollama while models are evaluated");
        }

        // Arrange, the stand in answers the first rightly, the second with nothing of use, and fails the third
        EvaluationRunner runner = await RunnerAsync([FakeOllama.BigModel]);
        EvaluationQuestion[] questions =
        [
            new("right", FakeOllama.DebtsQuestion, new EvaluationExpectation([], ["nothing"]))
            {
                // Right again only when it's asked in the same chat
                FollowUps =
                [
                    new EvaluationQuestion("right, again", FakeOllama.DebtsQuestion,
                        new EvaluationExpectation([], ["nothing"]))
                ]
            },
            new("wrong", "Anything", new EvaluationExpectation([12.34m], [])),
            new("failed", FakeOllama.BrokenQuestion, new EvaluationExpectation([], []))
        ];

        // Act
        List<EvaluationResult> results =
            await runner.RunAsync([FakeOllama.BigModel], questions, repeats: 2).ToListAsync(CancellationToken);
        string report = EvaluationReport.Write(results, Thinking);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(results.Select(static x => x.Outcome)).IsEquivalentTo([
                EvaluationOutcome.Right, EvaluationOutcome.Right, EvaluationOutcome.Wrong, EvaluationOutcome.Failed,
                EvaluationOutcome.Right, EvaluationOutcome.Right, EvaluationOutcome.Wrong, EvaluationOutcome.Failed
            ]);
            await Assert.That(report).Contains("| right | 2/2 |");
            await Assert.That(report).Contains("2 (25%)");
        }
    }

    private static string Thinking => EvaluationSettings.Think ? "on" : "off";

    /// <summary>
    /// Asks as a new user with the evaluation's data, AI on and the models to use.
    /// </summary>
    private async Task<EvaluationRunner> RunnerAsync(IReadOnlyList<string> models)
    {
        await new AiModelSettingsApiClient(Http(App.FirstUser)).SaveSettingsAsync(
            new SaveAiModelSettings { Allowed = models, Default = models[0] }, CancellationToken);
        SignedInUser user = await RegisterUserAsync(at: EvaluationUser.Now);
        await EvaluationUser.SeedAsync(Scenario, user.Username, DbContextFactory);
        IHttpClientFactory http = Http(user);
        await new AiApiClient(http).ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);
        return new EvaluationRunner(new AiChatApiClient(http), new AiConversationApiClient(http), EvaluationSettings.Think);
    }

    private IHttpClientFactory Http(SignedInUser user) => ApiFor(user).Get<IHttpClientFactory>();
}
