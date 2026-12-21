#if DEBUG
namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// A transaction the Debug page's test history copies back, on its day where the user is. Debug builds only.
/// </summary>
/// <param name="Day">Its day.</param>
/// <param name="Description">What it was.</param>
/// <param name="Amount">What it was for.</param>
internal sealed record TestHistoryRow(DateOnly Day, string Description, decimal Amount);
#endif
