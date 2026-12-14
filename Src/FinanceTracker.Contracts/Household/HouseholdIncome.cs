namespace FinanceTracker.Contracts.Household;

/// <summary>
/// What the household takes home a month, see <see cref="Services.IHouseholdMemberService.GetHouseholdIncomeAsync"/>.
/// </summary>
public sealed record HouseholdIncome
{
    /// <summary>
    /// The user first, then their household members by name.
    /// </summary>
    public List<PersonIncome> People { get; init; } = [];

    /// <summary>
    /// Everyone's monthly income together.
    /// </summary>
    public decimal Monthly { get; init; }

    /// <summary>
    /// Whether anyone's income is known.
    /// </summary>
    public bool IsKnown { get; init; }

    /// <summary>
    /// Whether it's only the user's own income, as they chose Just me.
    /// </summary>
    public bool IsJustYou { get; init; }
}
