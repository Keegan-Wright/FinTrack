namespace FinanceTracker.Ai.Tools.SettleUp;

/// <summary>
/// What's owed between the user and each person in their household.
/// </summary>
/// <param name="People">Each person, by name.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record SettleUpSummary(List<SettleUpPersonFound> People, string Link)
{
    /// <summary>
    /// Says when there's no one to settle up with.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;
}
