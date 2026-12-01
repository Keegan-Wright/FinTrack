namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// A question with a known answer.
/// </summary>
/// <param name="Id">Its short name in the report.</param>
/// <param name="Text">What's asked.</param>
/// <param name="Expectations">The ways an answer can be right, any one of them.</param>
public sealed record EvaluationQuestion(string Id, string Text, params EvaluationExpectation[] Expectations)
{
    /// <summary>
    /// Which questions it's one of.
    /// </summary>
    public EvaluationSet Set { get; init; }

    /// <summary>
    /// Questions asked after it in the same chat, in order, which lean on what came before.
    /// </summary>
    public EvaluationQuestion[] FollowUps { get; init; } = [];

    /// <summary>
    /// Amounts that aren't in the data but are right, such as what's left of a target. An answer needn't have them.
    /// </summary>
    public decimal[] WorkedOutAmounts { get; init; } = [];

    /// <summary>
    /// Amounts that make an answer wrong whatever else it says, e.g. money counted twice.
    /// </summary>
    public decimal[] ForbiddenAmounts { get; init; } = [];

    /// <summary>
    /// Patterns that make an answer wrong whatever else it says, ignoring case.
    /// </summary>
    public string[] ForbiddenPatterns { get; init; } = [];
}
