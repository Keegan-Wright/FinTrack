namespace FinanceTracker.Ai.Chat;

/// <summary>
/// The user already has an answer on its way.
/// </summary>
public sealed class AiBusyException : InvalidOperationException
{
    /// <summary>
    /// Busy, with no more said.
    /// </summary>
    public AiBusyException() : base("An answer is already on its way.")
    {
    }

    /// <param name="message">What's busy.</param>
    public AiBusyException(string message) : base(message)
    {
    }

    /// <param name="message">What's busy.</param>
    /// <param name="innerException">What failed.</param>
    public AiBusyException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
