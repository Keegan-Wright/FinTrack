namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// The AI module's API addresses.
/// </summary>
public static class AiRoutes
{
    /// <summary>
    /// Whether AI is set up for the install, and whether the signed in user has turned it on.
    /// </summary>
    public const string Status = "api/ai/status";

    /// <summary>
    /// Turns AI on or off for the signed in user.
    /// </summary>
    public const string OptIn = "api/ai/opt-in";

    /// <summary>
    /// The models the signed in user can choose, and the one they use.
    /// </summary>
    public const string Models = "api/ai/models";

    /// <summary>
    /// Chooses the model the signed in user's questions go to.
    /// </summary>
    public const string ChosenModel = "api/ai/models/chosen";

    /// <summary>
    /// Which models users may use, for admins.
    /// </summary>
    public const string ModelSettings = "api/ai/settings/models";

    /// <summary>
    /// Asks a question, streaming the answer.
    /// </summary>
    public const string Chat = "api/ai/chat";

    /// <summary>
    /// The signed in user's conversations.
    /// </summary>
    public const string Conversations = "api/ai/conversations";

    /// <summary>
    /// A summary of a review, see <see cref="Reviews.IAiReviewSummaryService"/>.
    /// </summary>
    public const string ReviewSummary = "api/ai/review-summary";
}
