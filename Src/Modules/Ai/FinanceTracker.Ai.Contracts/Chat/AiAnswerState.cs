namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// How an answer ended.
/// </summary>
public enum AiAnswerState
{
    /// <summary>
    /// The model finished it.
    /// </summary>
    Complete = 1,

    /// <summary>
    /// The user stopped it, or left. What had arrived is kept.
    /// </summary>
    Stopped = 2,

    /// <summary>
    /// The model or its provider failed. What had arrived is kept.
    /// </summary>
    Failed = 3
}
