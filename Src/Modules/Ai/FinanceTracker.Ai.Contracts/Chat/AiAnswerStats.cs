namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// How long an answer took and how much the model read and wrote for it.
/// </summary>
/// <param name="EndedAt">When it ended, in UTC.</param>
/// <param name="Duration">How long it took from being asked, looking things up included.</param>
/// <param name="TokensRead">The tokens the model read, across every time it was asked for the answer, null when the
/// provider didn't say.</param>
/// <param name="TokensWritten">The tokens it wrote, any thinking included, null when the provider didn't say.</param>
public sealed record AiAnswerStats(DateTime EndedAt, TimeSpan Duration, long? TokensRead, long? TokensWritten);
