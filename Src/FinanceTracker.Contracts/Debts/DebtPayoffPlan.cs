using System.ComponentModel;
using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Debts;

/// <summary>
/// When the user is debt free paying the highest rate first, the smallest balance first, or each debt as it is now.
/// </summary>
public class DebtPayoffPlan
{
    /// <summary>
    /// What the plan was worked out with, the saved choice or one being tried.
    /// </summary>
    [Description("What the plan was worked out with")]
    public required DebtPayoffSettings Settings { get; init; }

    /// <summary>
    /// The highest interest rate first.
    /// </summary>
    [Description("Paying the highest interest rate first")]
    public required DebtPayoffOutcome Avalanche { get; init; }

    /// <summary>
    /// The smallest balance first.
    /// </summary>
    [Description("Paying the smallest balance first")]
    public required DebtPayoffOutcome Snowball { get; init; }

    /// <summary>
    /// Each debt with only its own payment, no extra and nothing moving on when one clears.
    /// </summary>
    [Description("Each debt with only its own payment, to compare")]
    public required DebtPayoffOutcome AsTheyAre { get; init; }

    /// <summary>
    /// The outcome for the strategy in <see cref="Settings"/>.
    /// </summary>
    [JsonIgnore]
    public DebtPayoffOutcome Chosen => Settings.Strategy == PayoffStrategy.Snowball ? Snowball : Avalanche;

    /// <summary>
    /// How many mortgages were left out, 0 when they're in or there are none.
    /// </summary>
    [Description("How many mortgages were left out")]
    public int MortgagesLeftOut { get; init; }
}
