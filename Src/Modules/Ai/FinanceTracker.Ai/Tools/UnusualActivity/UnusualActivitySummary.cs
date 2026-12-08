namespace FinanceTracker.Ai.Tools.UnusualActivity;

/// <summary>
/// Payments worth a second look over a period, newest first.
/// </summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
/// <param name="Payments">Each, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more than shown.</param>
public sealed record UnusualActivitySummary(DateOnly From, DateOnly To, List<UnusualFound> Payments,
    bool MoreThanShown)
{
    /// <summary>
    /// The dates it covers in words.
    /// </summary>
    public string Period => ToolText.Period(From, To);

    /// <summary>
    /// Says when nothing was found.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// The accounts it's narrowed to, null for all.
    /// </summary>
    public List<string>? OnAccounts { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
