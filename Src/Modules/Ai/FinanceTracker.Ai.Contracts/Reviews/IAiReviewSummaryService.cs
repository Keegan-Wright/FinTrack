namespace FinanceTracker.Ai.Contracts.Reviews;

/// <summary>
/// Writes a short summary of the monthly review or year in review. The model is given the review's figures only,
/// never transactions.
/// </summary>
public interface IAiReviewSummaryService
{
    /// <summary>
    /// Writes a summary of the review <paramref name="write"/> names.
    /// </summary>
    /// <param name="write">Which review.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AiReviewSummary> WriteAsync(WriteReviewSummary write, CancellationToken cancellationToken);
}
