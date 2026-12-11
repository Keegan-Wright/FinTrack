using FinanceTracker.Ai.Contracts.Chat;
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

    /// <summary>
    /// Logs at warning <c>{model} failed to answer, {failure} from {exceptionType}</c>. Only the exception's type, its
    /// message can hold what was said.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="model">The model.</param>
    /// <param name="failure">Why it failed.</param>
    /// <param name="exceptionType">The type of what was thrown.</param>
    [LoggerMessage(LogLevel.Warning, "{model} failed to answer, {failure} from {exceptionType}")]
    public static partial void LogAnswerFailed(this ILogger logger, string model, AiFailure failure,
        string? exceptionType);

    /// <summary>
    /// Logs at warning <c>{model} couldn't read a receipt, {failure} from {exceptionType}</c>. Only the exception's
    /// type, its message can hold what the receipt says.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="model">The model.</param>
    /// <param name="failure">Why it failed.</param>
    /// <param name="exceptionType">The type of what was thrown.</param>
    [LoggerMessage(LogLevel.Warning, "{model} couldn't read a receipt, {failure} from {exceptionType}")]
    public static partial void LogReceiptNotRead(this ILogger logger, string model, AiFailure failure,
        string? exceptionType);

    /// <summary>
    /// Logs at information <c>Read {count} receipts for {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="count">How many.</param>
    /// <param name="userId">Whose.</param>
    [LoggerMessage(LogLevel.Information, "Read {count} receipts for {userId}")]
    public static partial void LogReceiptsRead(this ILogger logger, int count, Guid userId);

    /// <summary>
    /// Logs at error <c>Reading receipts failed for {userId}</c>.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="userId">Whose.</param>
    /// <param name="exception">What failed.</param>
    [LoggerMessage(LogLevel.Error, "Reading receipts failed for {userId}")]
    public static partial void LogReceiptsFailed(this ILogger logger, Guid userId, Exception exception);
}
