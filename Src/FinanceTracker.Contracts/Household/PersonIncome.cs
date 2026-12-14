namespace FinanceTracker.Contracts.Household;

/// <summary>
/// One person's part of the household income.
/// </summary>
public sealed record PersonIncome
{
    /// <summary>
    /// The household member, null for a user not yet in their own household.
    /// </summary>
    public Guid? HouseholdMemberId { get; init; }

    /// <summary>
    /// Whether it's the user themselves.
    /// </summary>
    public bool IsYou { get; init; }

    /// <summary>
    /// Their full name, null for a user not yet in their own household.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Where <see cref="Monthly"/> comes from.
    /// </summary>
    public IncomeSource Source { get; init; }

    /// <summary>
    /// What they take home a month, their latest pay when it comes from <see cref="IncomeSource.Pay"/>.
    /// </summary>
    public decimal Monthly { get; init; }
}
