#if FINTRACK_AI
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

[Category("AiModule")]
public class EvaluationReportTests
{
    [Test]
    public async Task Write_RightAnswerWithAnUncheckedAmount_IsQuotedWithTheAmount()
    {
        // Arrange, only the second amount isn't in the data
        EvaluationResult result = Result(EvaluationOutcome.Right, "You spent £10.00, or £5.00 each.",
            new AiAmountCheck("£10.00", "Totals"), new AiAmountCheck("£5.00", FoundIn: null));

        // Act
        string report = EvaluationReport.Write([result], "off");

        // Assert
        string quoted = report[report.IndexOf("## Right, with unchecked amounts", StringComparison.Ordinal)..];
        await Assert.That(quoted).Contains("> You spent £10.00, or £5.00 each.");
        await Assert.That(quoted).Contains("- Unchecked: £5.00");
    }

    [Test]
    public async Task Write_RightAnswerWithEveryAmountFound_IsNotQuoted()
    {
        // Arrange
        EvaluationResult result = Result(EvaluationOutcome.Right, "You spent £10.00.",
            new AiAmountCheck("£10.00", "Totals"));

        // Act
        string report = EvaluationReport.Write([result], "off");

        // Assert
        await Assert.That(report).DoesNotContain("You spent £10.00.");
    }

    [Test]
    public async Task Write_WrongAnswerWithAnUncheckedAmount_IsQuotedOnce()
    {
        // Arrange
        EvaluationResult result = Result(EvaluationOutcome.Wrong, "You spent £7.00.",
            new AiAmountCheck("£7.00", FoundIn: null));

        // Act
        string report = EvaluationReport.Write([result], "off");

        // Assert
        await Assert.That(report.Split("> You spent £7.00.")).Count().IsEqualTo(2);
        await Assert.That(report).Contains("- Unchecked: £7.00");
    }

    private static EvaluationResult Result(EvaluationOutcome outcome, string text, params AiAmountCheck[] checks) =>
        new("any", EvaluationQuestions.All[0], outcome,
            new AiAnswer
            {
                Provider = "Ollama", Model = "any", Text = text, State = AiAnswerState.Complete, Checks = checks
            });
}
#endif
