namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// Why an answer failed.
/// </summary>
public enum AiFailure
{
    /// <summary>
    /// Something else went wrong.
    /// </summary>
    Other = 1,

    /// <summary>
    /// The provider couldn't be reached, or took too long.
    /// </summary>
    Unavailable = 2,

    /// <summary>
    /// The provider no longer has the model.
    /// </summary>
    ModelMissing = 3
}
