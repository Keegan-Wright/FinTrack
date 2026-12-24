using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Debts;

/// <summary>
/// The debt payoff plan a user chose. Which debt goes first, how much more they pay a month, and whether mortgages are
/// in it. One per user.
/// </summary>
public sealed class DebtPayoffSettings : AggregateRoot
{
    /// <summary>
    /// The most a month a plan can add.
    /// </summary>
    public const decimal MostExtra = 1_000_000;

    [Obsolete("EF Use Only")]
    private DebtPayoffSettings()
    {
    }

    /// <param name="userId">The user they're for.</param>
    public DebtPayoffSettings(Guid userId) : base(userId)
    {
    }

    /// <summary>
    /// Which debt the extra goes to first.
    /// </summary>
    public PayoffStrategy Strategy { get; private set; } = PayoffStrategy.Avalanche;

    /// <summary>
    /// How much more than the debts' own payments goes towards them a month.
    /// </summary>
    public decimal Extra { get; private set; }

    /// <summary>
    /// Whether mortgages are in the plan.
    /// </summary>
    public bool IncludeMortgages { get; private set; }

    /// <summary>
    /// Changes the plan.
    /// </summary>
    /// <param name="strategy">Which debt the extra goes to first.</param>
    /// <param name="extra">How much more goes towards them a month.</param>
    /// <param name="includeMortgages">Whether mortgages are in it.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="extra"/> is negative or more than
    /// <see cref="MostExtra"/>, or <paramref name="strategy"/> isn't one.</exception>
    public void Change(PayoffStrategy strategy, decimal extra, bool includeMortgages)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(extra);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(extra, MostExtra);

        if (!Enum.IsDefined(strategy))
        {
            throw new ArgumentOutOfRangeException(nameof(strategy), strategy, "Not a payoff strategy.");
        }

        Strategy = strategy;
        Extra = extra;
        IncludeMortgages = includeMortgages;
    }
}
