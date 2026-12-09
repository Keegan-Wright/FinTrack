using MudBlazor;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// One of <see cref="DateRangePresets"/>' quick picks, remembering which, so a saved view keeps to e.g. the last 3
/// months as the days move on rather than the dates it was saved with.
/// </summary>
public sealed class PresetDateRange : DateRange
{
    /// <param name="period">The pick's key in a filter link, e.g. <c>last-3-months</c>.</param>
    /// <param name="label">How it reads, e.g. <c>Last 3 months</c>.</param>
    /// <param name="start">The first day.</param>
    /// <param name="end">The last day.</param>
    public PresetDateRange(string period, string label, DateTime start, DateTime end) : base(start, end)
    {
        Period = period;
        Label = label;
    }

    /// <summary>
    /// The pick's key in a filter link, e.g. <c>last-3-months</c>.
    /// </summary>
    public string Period { get; }

    /// <summary>
    /// How it reads, e.g. <c>Last 3 months</c>.
    /// </summary>
    public string Label { get; }
}
