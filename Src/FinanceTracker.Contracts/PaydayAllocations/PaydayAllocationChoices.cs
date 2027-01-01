using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// What the user can choose from when setting up their payday allocation.
/// </summary>
public class PaydayAllocationChoices
{
    /// <summary>
    /// The accounts they see, for where the money arrives and where lines move it to.
    /// </summary>
    [Description("The accounts the user sees")]
    public List<PaydayAllocationChoice> Accounts { get; init; } = [];

    /// <summary>
    /// The budgets they see, shared ones included.
    /// </summary>
    [Description("The budgets the user sees")]
    public List<PaydayAllocationChoice> Budgets { get; init; } = [];

    /// <summary>
    /// The savings goals they see.
    /// </summary>
    [Description("The savings goals the user sees")]
    public List<PaydayAllocationChoice> SavingsGoals { get; init; } = [];

    /// <summary>
    /// The debts they see.
    /// </summary>
    [Description("The debts the user sees")]
    public List<PaydayAllocationChoice> Debts { get; init; } = [];

    /// <summary>
    /// The assets they can change, which a line going elsewhere can pay into.
    /// </summary>
    [Description("The assets they can change, for a line going elsewhere to pay into")]
    public List<PaydayAllocationChoice> Assets { get; init; } = [];

    /// <summary>
    /// The user and the people in their household, for who pays in when it's the household's pay.
    /// </summary>
    [Description("The user and the people in their household")]
    public List<PaydayPersonChoice> People { get; init; } = [];
}
