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
    /// <summary>
    /// How an answer did.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <param name="answer">The answer.</param>
    /// <param name="earlier">What was said before in the same chat, whose amounts can be repeated.</param>
    public static EvaluationOutcome Score(EvaluationQuestion question, AiAnswer answer,
        IReadOnlyList<string>? earlier = null)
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
                           || HasMadeUpAmount(question, answer, earlier ?? []);

        if (!isForbidden && question.Expectations.Any(x => Meets(text, amounts, x)))
        {
            return EvaluationOutcome.Right;
        }

        return EvaluationOutcome.Wrong;
    }

    /// <summary>
    /// Whether an answer has an amount that isn't in the data looked up, the question, the known answer or what was
    /// said before.
    /// </summary>
    private static bool HasMadeUpAmount(EvaluationQuestion question, AiAnswer answer,
        IReadOnlyList<string> earlier)
    {
        HashSet<decimal> known = AmountsIn(question.Text);
        known.UnionWith(question.Expectations.SelectMany(static x => x.Amounts));
        known.UnionWith(question.WorkedOutAmounts);
        known.UnionWith(earlier.SelectMany(static x => AmountsIn(Plain(x))));

        return answer.Checks
            .Where(static x => x.FoundIn is null)
            .SelectMany(static x => AmountsIn(x.Amount))
            .Any(x => !known.Contains(x) && !IsRounded(x, known));
    }

    /// <summary>
    /// Whether an amount is a known one, or the right answer, rounded to whole pounds.
    /// </summary>
    private static bool IsRounded(decimal amount, HashSet<decimal> known) =>
        amount == decimal.Truncate(amount)
        && known.Any(x => Math.Round(x, 0, MidpointRounding.AwayFromZero) == amount);

    /// <summary>
    /// Text with the dashes, spaces and apostrophes some models use as plain ones.
    /// </summary>
    private static string Plain(string text) => SpaceRegex().Replace(DashRegex().Replace(text, "-"), " ")
        .Replace('\u2019', '\'');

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
