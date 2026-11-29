namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Who has an answer on its way. One each, so a conversation is never added to from two places at once and nobody
/// can tie up the AI server. Shared by the whole app.
/// </summary>
public interface IAnswersInProgress
{
    /// <summary>
    /// Starts an answer for the user, until it's disposed.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <exception cref="AiBusyException">They already have one on its way.</exception>
    IDisposable Start(Guid userId);
}
