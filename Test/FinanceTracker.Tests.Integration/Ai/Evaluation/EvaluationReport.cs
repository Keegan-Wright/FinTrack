using System.Globalization;
using System.Text;
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// The evaluation in Markdown. Each model's totals, how each question went, then every answer that wasn't right, and
/// every right one with an amount that isn't in the data looked up.
/// </summary>
public static class EvaluationReport
{
    public static string Write(IReadOnlyList<EvaluationResult> results, string thinking)
    {
        StringBuilder report = new();
        report.AppendLine("# AI evaluation").AppendLine();
        report.AppendLine(CultureInfo.InvariantCulture, $"Thinking {thinking}.").AppendLine();

        List<string> models = results.Select(static x => x.Model).Distinct().ToList();
        WriteModels(report, results, models);
        WriteQuestions(report, results, models);
        WriteMistakes(report, results);
        WriteUnchecked(report, results);

        return report.ToString();
    }

    private static void WriteModels(StringBuilder report, IReadOnlyList<EvaluationResult> results,
        List<string> models)
    {
        report.AppendLine("| Model | Right | First questions | Later questions | Held out | Wrong | Empty | Failed | " +
                          "Unchecked amounts | Median | Slowest | Tokens written |");

        report.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");

        foreach (string model in models)
        {
            List<EvaluationResult> own = results.Where(x => x.Model == model).ToList();

            List<TimeSpan> durations = own
                .Select(static x => x.Answer.Stats?.Duration)
                .OfType<TimeSpan>()
                .Order()
                .ToList();

            int uncheckedAmounts = own.Sum(static x => Unchecked(x).Count);
            double written = own.Average(static x => x.Answer.Stats?.TokensWritten ?? 0);

            report.AppendLine(CultureInfo.InvariantCulture,
                $"| `{model}` | {Share(own, EvaluationOutcome.Right)} | {RightOf(own, EvaluationSet.First)} | " +
                $"{RightOf(own, EvaluationSet.Later)} | {RightOf(own, EvaluationSet.HeldOut)} | " +
                $"{Share(own, EvaluationOutcome.Wrong)} | {Share(own, EvaluationOutcome.Empty)} | " +
                $"{Share(own, EvaluationOutcome.Failed)} | {uncheckedAmounts} | " +
                $"{Seconds(durations, durations.Count / 2)} | {Seconds(durations, durations.Count - 1)} | " +
                $"{written:N0} |");
        }

        report.AppendLine();
    }

    private static void WriteQuestions(StringBuilder report, IReadOnlyList<EvaluationResult> results,
        List<string> models)
    {
        report.AppendLine(CultureInfo.InvariantCulture,
            $"| Question | {string.Join(" | ", models.Select(static x => $"`{x}`"))} |");

        report.AppendLine(CultureInfo.InvariantCulture, $"|---|{string.Concat(models.Select(static _ => "---|"))}");

        foreach (string id in results.Select(static x => x.Question.Id).Distinct())
        {
            IEnumerable<string> cells = models.Select(model =>
            {
                List<EvaluationResult> own = results.Where(x => x.Model == model && x.Question.Id == id).ToList();
                return $"{own.Count(static x => x.Outcome == EvaluationOutcome.Right)}/{own.Count}";
            });

            report.AppendLine(CultureInfo.InvariantCulture, $"| {id} | {string.Join(" | ", cells)} |");
        }

        report.AppendLine();
    }

    private static void WriteMistakes(StringBuilder report, IReadOnlyList<EvaluationResult> results)
    {
        report.AppendLine("## Not right").AppendLine();

        foreach (EvaluationResult result in results.Where(static x => x.Outcome != EvaluationOutcome.Right))
        {
            WriteAnswer(report, result);
        }
    }

    private static void WriteUnchecked(StringBuilder report, IReadOnlyList<EvaluationResult> results)
    {
        report.AppendLine("## Right, with unchecked amounts").AppendLine();

        foreach (EvaluationResult result in results.Where(static x =>
                     x.Outcome == EvaluationOutcome.Right && Unchecked(x).Count > 0))
        {
            WriteAnswer(report, result);
        }
    }

    private static void WriteAnswer(StringBuilder report, EvaluationResult result)
    {
        report.AppendLine(CultureInfo.InvariantCulture,
            $"**{result.Question.Id}**, `{result.Model}`, {result.Outcome}").AppendLine();

        foreach (string line in result.Answer.Text.Split('\n'))
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"> {line}");
        }

        foreach (AiSource source in result.Answer.Sources)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"- {source.Name} {source.Details}");
        }

        foreach (string refusal in result.Answer.Refusals)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"- {refusal}");
        }

        List<string> amounts = Unchecked(result);

        if (amounts.Count > 0)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"- Unchecked: {string.Join(", ", amounts)}");
        }

        report.AppendLine();
    }

    /// <summary>
    /// The amounts in an answer that aren't in the data the model looked up.
    /// </summary>
    private static List<string> Unchecked(EvaluationResult result) => result.Answer.Checks
        .Where(static x => x.FoundIn is null)
        .Select(static x => x.Amount)
        .ToList();

    private static string Share(List<EvaluationResult> results, EvaluationOutcome outcome)
    {
        int count = results.Count(x => x.Outcome == outcome);

        return string.Create(CultureInfo.InvariantCulture, $"{count} ({100.0 * count / results.Count:N0}%)");
    }

    private static string RightOf(List<EvaluationResult> results, EvaluationSet set)
    {
        List<EvaluationResult> inSet = results.Where(x => x.Question.Set == set).ToList();

        return string.Create(CultureInfo.InvariantCulture,
            $"{inSet.Count(static x => x.Outcome == EvaluationOutcome.Right)}/{inSet.Count}");
    }

    private static string Seconds(List<TimeSpan> durations, int index)
    {
        if (durations.Count == 0)
        {
            return "none";
        }

        return string.Create(CultureInfo.InvariantCulture, $"{durations[index].TotalSeconds:N1}s");
    }
}
