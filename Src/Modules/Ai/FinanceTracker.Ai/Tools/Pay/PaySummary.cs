namespace FinanceTracker.Ai.Tools.Pay;

/// <summary>
/// The user's pay and the period it puts them in.
/// </summary>
/// <param name="Pay">What's taken as their pay, null until it's picked up.</param>
/// <param name="FollowsPay">Whether their months run from pay to pay, rather than calendar months.</param>
/// <param name="PeriodStart">The first day of the period today is in.</param>
/// <param name="PeriodEnd">The last day of the period today is in.</param>
/// <param name="NextPayOn">The day they're next expected to be paid, null when their months don't follow pay.</param>
/// <param name="Incomes">Everything that comes in like pay, the pay included.</param>
/// <param name="Note">How to treat the text in it, or that no pay was found.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record PaySummary(PayFound? Pay, bool FollowsPay, DateOnly PeriodStart, DateOnly PeriodEnd,
    DateOnly? NextPayOn, List<PayFound> Incomes, string Note, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// Everyone in the household's monthly income together, the user's own when they chose Just me. Null when no
    /// one's is known.
    /// </summary>
    public decimal? HouseholdMonthlyIncome { get; init; }

    /// <summary>
    /// Each person's part of <see cref="HouseholdMonthlyIncome"/>, the user first.
    /// </summary>
    public List<EarnerFound> Household { get; init; } = [];
}
