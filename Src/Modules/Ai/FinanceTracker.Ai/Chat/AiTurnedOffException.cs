namespace FinanceTracker.Ai.Chat;

/// <summary>
/// The user hasn't turned AI on, or the install has the chat off.
/// </summary>
public sealed class AiTurnedOffException : InvalidOperationException
{
    /// <summary>
    /// Turned off, with no more said.
    /// </summary>
    public AiTurnedOffException() : base("AI isn't turned on.")
    {
    }

    /// <param name="message">What's off.</param>
    public AiTurnedOffException(string message) : base(message)
    {
    }

    /// <param name="message">What's off.</param>
    /// <param name="innerException">What failed.</param>
    public AiTurnedOffException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
