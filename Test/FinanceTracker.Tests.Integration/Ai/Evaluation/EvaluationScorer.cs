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

        string text = Plain(answer.Text);
        HashSet<decimal> amounts = AmountsIn(text);
        bool isForbidden = question.ForbiddenAmounts.Any(amounts.Contains)
                           || question.ForbiddenPatterns.Any(x => Matches(text, x))
                           || HasMadeUpAmount(question, answer);
        if (!isForbidden && question.Expectations.Any(x => Meets(text, amounts, x)))
        {
            return EvaluationOutcome.Right;
        }

        return EvaluationOutcome.Wrong;
    }

    /// <summary>
    /// Whether an answer has an amount that isn't in the data looked up, the question or the known answer.
    /// </summary>
    private static bool HasMadeUpAmount(EvaluationQuestion question, AiAnswer answer)
    {
        HashSet<decimal> known = AmountsIn(question.Text);
        known.UnionWith(question.Expectations.SelectMany(static x => x.Amounts));
        return answer.Checks
            .Where(static x => x.FoundIn is null)
            .SelectMany(static x => AmountsIn(x.Amount))
            .Any(x => !known.Contains(x));
    }

    /// <summary>
    /// Text with the dashes and spaces some models use in dates and amounts as plain ones.
    /// </summary>
    private static string Plain(string text) => SpaceRegex().Replace(DashRegex().Replace(text, "-"), " ");

    private static bool Meets(string text, HashSet<decimal> amounts, EvaluationExpectation expectation) =>
        expectation.Amounts.All(amounts.Contains) && expectation.Patterns.All(x => Matches(text, x));

    private static bool Matches(string text, string pattern) =>
        Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));

    private static HashSet<decimal> AmountsIn(string text) => NumberRegex().Matches(text)
        .Select(static x => decimal.Parse(x.Value, NumberStyles.Number, CultureInfo.InvariantCulture))
        .ToHashSet();

    [GeneratedRegex(@"[\u2010-\u2015\u2212]")]
    private static partial Regex DashRegex();

    [GeneratedRegex(@"[\u00A0\u2009\u202F]")]
    private static partial Regex SpaceRegex();

    [GeneratedRegex(@"\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?")]
    private static partial Regex NumberRegex();
}
#endif
