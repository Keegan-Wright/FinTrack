namespace FinanceTracker.Ai.Chat;

/// <summary>
/// The AI module's telemetry. How long models took and how many tokens, never what was said.
/// </summary>
internal static class AiTelemetry
{
    /// <summary>
    /// The activity source and meter the models' calls are recorded on.
    /// </summary>
    public const string SourceName = "FinanceTracker.Ai";
}
