namespace FinanceTracker.Infrastructure.Exports.Pdf;

/// <summary>
/// One bar on an <see cref="AmountChart"/>, e.g. a month.
/// </summary>
/// <param name="Label">What's under it, e.g. <c>Dec 26</c>.</param>
/// <param name="Amount">How tall it is.</param>
/// <param name="Average">Where the average is marked across it, null for no mark.</param>
internal sealed record AmountChartBar(string Label, decimal Amount, decimal? Average);
