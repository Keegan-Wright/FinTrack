using System.Globalization;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// What to evaluate, from the environment, see <see cref="AiEvaluationTests"/>.
/// </summary>
public static class EvaluationSettings
{
    /// <summary>
    /// The variable giving the real Ollama to ask, e.g. <c>http://localhost:11434</c>.
    /// </summary>
    public const string EndpointVariable = "FINTRACK_EVAL_OLLAMA";

    /// <summary>
    /// The variable giving the models to ask, separated by commas.
    /// </summary>
    public const string ModelsVariable = "FINTRACK_EVAL_MODELS";

    /// <summary>
    /// The variable giving how many times to ask each question.
    /// </summary>
    public const string RepeatsVariable = "FINTRACK_EVAL_REPEATS";

    /// <summary>
    /// The variable giving whether models that can think do so before they answer, <c>true</c> or <c>false</c>, on
    /// when it isn't set as chats start with it on.
    /// </summary>
    public const string ThinkVariable = "FINTRACK_EVAL_THINK";

    /// <summary>
    /// The real Ollama to ask, null when not evaluating.
    /// </summary>
    public static string? Endpoint => Value(EndpointVariable);

    /// <summary>
    /// Whether models that can think do so before they answer.
    /// </summary>
    public static bool Think => bool.Parse(Value(ThinkVariable) ?? "true");

    /// <summary>
    /// The models to ask.
    /// </summary>
    public static IReadOnlyList<string> Models => (Value(ModelsVariable) ?? "qwen3.5:9b,qwen3.5:4b")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// How many times to ask each question, as a model's answers vary from one run to the next.
    /// </summary>
    public static int Repeats => int.Parse(Value(RepeatsVariable) ?? "3",
        CultureInfo.InvariantCulture);

    private static string? Value(string variable)
    {
        string? value = Environment.GetEnvironmentVariable(variable);

        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
