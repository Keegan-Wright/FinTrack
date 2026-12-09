namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// A saved view pinned to the dashboard, with what its filters match.
/// </summary>
public sealed class PinnedViewTotals
{
    /// <summary>
    /// The view's id.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// What it's called.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Who shares it with the user, null when it's their own.
    /// </summary>
    public string? SharedBy { get; init; }

    /// <summary>
    /// The transactions page with the view open.
    /// </summary>
    public string Href { get; init; } = string.Empty;

    /// <summary>
    /// The days it covers, e.g. <c>Last 3 months</c> or <c>Any time</c>.
    /// </summary>
    public string Dates { get; init; } = string.Empty;

    /// <summary>
    /// Money in.
    /// </summary>
    public decimal MoneyIn { get; init; }

    /// <summary>
    /// Money out, below 0.
    /// </summary>
    public decimal MoneyOut { get; init; }

    /// <summary>
    /// How many transactions it matches.
    /// </summary>
    public int Count { get; init; }

    /// <summary>
    /// Money in less money out.
    /// </summary>
    public decimal Total => MoneyIn + MoneyOut;
}
