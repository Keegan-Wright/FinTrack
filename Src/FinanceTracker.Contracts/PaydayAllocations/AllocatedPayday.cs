using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// This payday's allocation, worked out from the user's budgets, goals, debts and bills as they stand.
/// </summary>
public class AllocatedPayday
{
    /// <summary>
    /// The payday the current period started on.
    /// </summary>
    [Description("The payday the current period started on")]
    public DateOnly PayDay { get; init; }

    /// <summary>
    /// The next payday, the day after the current period ends.
    /// </summary>
    [Description("The next payday")]
    public DateOnly NextPayDay { get; init; }

    /// <summary>
    /// What's shared out.
    /// </summary>
    [Description("What's shared out")]
    public decimal Amount { get; init; }

    /// <summary>
    /// Whether <see cref="Amount"/> is what's expected rather than what was seen arriving.
    /// </summary>
    [Description("Whether the amount is expected rather than seen")]
    public bool IsExpected { get; init; }

    /// <summary>
    /// Each line.
    /// </summary>
    [Description("Each line")]
    public List<AllocatedPaydayLine> Lines { get; init; } = [];

    /// <summary>
    /// Who pays into the shared account, empty unless it's the household's pay.
    /// </summary>
    [Description("Who pays into the shared account, empty unless it's the household's pay")]
    public List<PaydayPerson> People { get; init; } = [];

    /// <summary>
    /// The transfers to make, people paying in first, empty unless it's the household's pay.
    /// </summary>
    [Description("The transfers to make, empty unless it's the household's pay")]
    public List<PaydayTransfer> Transfers { get; init; } = [];

    /// <summary>
    /// What no line took, left to assign.
    /// </summary>
    [Description("What no line took, left to assign")]
    public decimal Left { get; init; }

    /// <summary>
    /// How much more the lines ask than there is.
    /// </summary>
    [Description("How much more the lines ask than there is")]
    public decimal ShortBy { get; init; }

    /// <summary>
    /// Whether every line's money has moved, or has nothing to move. Always false for a suggestion.
    /// </summary>
    [Description("Whether every line is done")]
    public bool IsDone { get; init; }
}
