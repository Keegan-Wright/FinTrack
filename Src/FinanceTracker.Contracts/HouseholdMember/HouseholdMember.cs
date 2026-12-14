using System.ComponentModel;

namespace FinanceTracker.Contracts.HouseholdMember;

/// <summary>
/// A member of the user's household.
/// </summary>
public class HouseholdMember
{
    /// <summary>
    /// The member's id.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Whether the member is the user themselves, who can't be removed, linked or recognised, and whose name is
    /// their own.
    /// </summary>
    [Description("Whether the member is the user themselves")]
    public bool IsYou { get; init; }

    /// <summary>
    /// Whether <see cref="MonthlyIncome"/> is filled in from the user's pay as it's found. Only for the user.
    /// </summary>
    [Description("Whether the income is filled in from the user's pay, only for the user themselves")]
    public bool IncomeFollowsPay { get; init; }

    /// <summary>
    /// The member's first name.
    /// </summary>
    public required string FirstName { get; init; }

    /// <summary>
    /// The member's last name.
    /// </summary>
    public required string LastName { get; init; }

    /// <summary>
    /// What the member takes home a month, null when not given.
    /// </summary>
    public decimal? MonthlyIncome { get; init; }

    /// <summary>
    /// How the member appears in transaction descriptions.
    /// </summary>
    public IReadOnlyList<string> PayeeNames { get; init; } = [];

    /// <summary>
    /// The member's own accounts, which aren't connected to the app.
    /// </summary>
    public IReadOnlyList<LinkedAccount> LinkedAccounts { get; init; } = [];

    /// <summary>
    /// The FinTrack user the member is, someone the user is linked with, null when they aren't one.
    /// </summary>
    [Description("The user the member is linked to, empty when they aren't one")]
    public Guid? LinkedUserId { get; init; }

    /// <summary>
    /// The linked user's username, null when they aren't one.
    /// </summary>
    [Description("The linked user's username, empty when they aren't one")]
    public string? LinkedUsername { get; init; }
}
