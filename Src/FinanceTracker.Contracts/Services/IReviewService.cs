using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// Looks back at a period or a year, worked out when asked so it reflects later changes such as retagging.
/// </summary>
public interface IReviewService
{
    /// <summary>
    /// The review of the period named after <paramref name="month"/> of <paramref name="year"/>, from pay to pay once
    /// the user's pay is followed, otherwise the calendar month.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, 1 to 12.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<MonthlyReview> GetMonthAsync(int year, int month, CancellationToken cancellationToken);

    /// <summary>
    /// The review of the year starting in <paramref name="year"/>.
    /// </summary>
    /// <param name="year">The year it starts in.</param>
    /// <param name="taxYear">Whether it's the UK tax year from 6 April rather than the calendar year.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<YearInReview> GetYearAsync(int year, bool taxYear, CancellationToken cancellationToken);
}
