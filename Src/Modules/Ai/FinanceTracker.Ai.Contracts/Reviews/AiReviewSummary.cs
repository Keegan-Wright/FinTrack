namespace FinanceTracker.Ai.Contracts.Reviews;

/// <summary>
/// A short summary of a review, written by AI from its figures.
/// </summary>
public sealed class AiReviewSummary
{
    /// <summary>
    /// What it wrote, a paragraph of plain text.
    /// </summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>
    /// The model that wrote it.
    /// </summary>
    public string Model { get; init; } = string.Empty;
}
