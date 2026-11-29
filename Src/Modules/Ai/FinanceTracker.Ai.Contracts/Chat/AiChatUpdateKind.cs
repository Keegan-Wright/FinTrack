namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// What an <see cref="AiChatUpdate"/> says.
/// </summary>
public enum AiChatUpdateKind
{
    /// <summary>
    /// The question is saved and the model's been asked. Always first.
    /// </summary>
    Started = 1,

    /// <summary>
    /// The model is looking something up.
    /// </summary>
    LookingUp = 2,

    /// <summary>
    /// Something the answer is worked out from.
    /// </summary>
    Source = 3,

    /// <summary>
    /// More of the answer.
    /// </summary>
    Text = 4,

    /// <summary>
    /// The answer has ended. Always last, unless the user stopped it.
    /// </summary>
    Finished = 5,

    /// <summary>
    /// A lookup was refused, as it was for something the user doesn't have.
    /// </summary>
    Refused = 6
}
