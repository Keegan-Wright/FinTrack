namespace FinanceTracker.Ai.Providers;

/// <summary>
/// A provider couldn't be reached, or answered with an error.
/// </summary>
public sealed class AiProviderUnavailableException : Exception
{
    /// <summary>
    /// Unavailable, with no more said.
    /// </summary>
    public AiProviderUnavailableException()
    {
    }

    /// <param name="message">What couldn't be reached.</param>
    public AiProviderUnavailableException(string message) : base(message)
    {
    }

    /// <param name="message">What couldn't be reached.</param>
    /// <param name="innerException">What failed.</param>
    public AiProviderUnavailableException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
