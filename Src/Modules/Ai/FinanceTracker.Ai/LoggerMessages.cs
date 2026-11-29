using Microsoft.Extensions.Logging;

namespace FinanceTracker.Ai;

/// <summary>
/// Source generated log messages for the AI module. Never anything a user or a model said.
/// </summary>
/// <remarks>
/// The methods take the logger as a <c>this</c> parameter rather than sitting in an <c>extension</c> block, as the
/// logging source generator only recognises the classic form.
/// </remarks>
internal static partial class LoggerMessages
{
    /// <summary>
    /// Logs at warning <c>Ollama couldn't be reached</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What failed.</param>
    [LoggerMessage(LogLevel.Warning, "Ollama couldn't be reached")]
    public static partial void LogOllamaUnavailable(this ILogger logger, Exception exception);
}
