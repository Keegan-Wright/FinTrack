namespace FinanceTracker.Ai.Tools.Renewals;

/// <summary>
/// What the user renews by a date.
/// </summary>
/// <param name="Renewals">Each one, soonest due first.</param>
/// <param name="Link">The renewals page.</param>
public sealed record RenewalList(List<RenewalSummary> Renewals, string Link)
{
    /// <summary>
    /// What to bear in mind about the result.
    /// </summary>
    public string? Note { get; init; }
}
