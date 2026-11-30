namespace FinanceTracker.Ai.Persistence;

/// <summary>
/// One of a user's conversations. The user is part of its key, so its tag covers whose it is.
/// </summary>
public class ConversationEntity
{
    /// <summary>
    /// The user.
    /// </summary>
    public Guid UserId { get; init; }

    /// <summary>
    /// Its id.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// Its title, the first question until it's renamed.
    /// </summary>
    public required string Title { get; set; }

    /// <summary>
    /// Whether models think before they answer in it.
    /// </summary>
    public bool Think { get; set; }

    /// <summary>
    /// When something was last asked in it, in UTC.
    /// </summary>
    public DateTime UpdatedAt { get; set; }
}
