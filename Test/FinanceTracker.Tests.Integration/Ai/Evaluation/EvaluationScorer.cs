#if FINTRACK_AI
using System.Globalization;
using System.Text.RegularExpressions;
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// Scores an answer against its question's known answer. By its amounts and words rather than by asking another model,
/// so the same answer always scores the same.
/// </summary>
public static partial class EvaluationScorer
{
    public static EvaluationOutcome Score(EvaluationQuestion question, AiAnswer answer)
    {
        if (answer.State != AiAnswerState.Complete)
        {
            return EvaluationOutcome.Failed;
        }

        if (string.IsNullOrWhiteSpace(answer.Text))
        {
            return EvaluationOutcome.Empty;
        }

        HashSet<decimal> amounts = AmountsIn(answer.Text);
        bool isForbidden = question.ForbiddenAmounts.Any(amounts.Contains)
                           || question.ForbiddenPatterns.Any(x => Matches(answer.Text, x));
        if (!isForbidden && question.Expectations.Any(x => Meets(answer.Text, amounts, x)))
        {
            return EvaluationOutcome.Right;
        }

        return EvaluationOutcome.Wrong;
    }

    private static bool Meets(string text, HashSet<decimal> amounts, EvaluationExpectation expectation) =>
        expectation.Amounts.All(amounts.Contains) && expectation.Patterns.All(x => Matches(text, x));

    private static bool Matches(string text, string pattern) =>
        Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));

    private static HashSet<decimal> AmountsIn(string text) => NumberRegex().Matches(text)
        .Select(static x => decimal.Parse(x.Value, NumberStyles.Number, CultureInfo.InvariantCulture))
        .ToHashSet();

    [GeneratedRegex(@"\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?")]
    private static partial Regex NumberRegex();
}
#endif
