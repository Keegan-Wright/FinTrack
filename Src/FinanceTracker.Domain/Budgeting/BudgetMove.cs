using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Budgeting;

/// <summary>
/// Money moved from one budget's month to another's, e.g. £30 from fun to food in November to cover overspending on
/// food. The budgets' limits stay as set. What a move takes from one it gives the other, so the total budgeted is the
/// same, and undoing it is deleting it.
/// </summary>
/// <remarks>
/// <see cref="AggregateRoot.UserId"/> is whoever made it. Anyone who sees a budget sees its moves, as they're part of
/// what it has that month, see <see cref="BudgetCalculator"/>.
/// </remarks>
public sealed class BudgetMove : AggregateRoot
{
    /// <summary>
    /// The most a note can be.
    /// </summary>
    public const int MostNoteLength = 200;

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private BudgetMove()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">Who moves it.</param>
    /// <param name="month">The month it's moved in.</param>
    /// <param name="fromBudgetId">The budget it's taken from.</param>
    /// <param name="toBudgetId">The budget it's given to.</param>
    /// <param name="amount">How much, above 0.</param>
    /// <param name="note">Why, if they said.</param>
    /// <exception cref="DomainRuleException">The budgets are the same, the amount isn't above 0, or the note is too
    /// long.</exception>
    public BudgetMove(Guid userId, BudgetMonth month, Guid fromBudgetId, Guid toBudgetId, decimal amount,
        string? note) : base(userId)
    {
        if (fromBudgetId == toBudgetId)
        {
            throw new DomainRuleException("Money can only be moved between two different budgets.");
        }

        if (amount <= 0)
        {
            throw new DomainRuleException("The amount moved must be above 0.");
        }

        string? trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        if (trimmed?.Length > MostNoteLength)
        {
            throw new DomainRuleException($"A note can be at most {MostNoteLength} characters.");
        }

        MonthStart = month.FirstDay;
        FromBudgetId = fromBudgetId;
        ToBudgetId = toBudgetId;
        Amount = amount;
        Note = trimmed;
    }

    /// <summary>
    /// The first day of the month it's moved in, which is how it's kept.
    /// </summary>
    public DateOnly MonthStart { get; private set; }

    /// <summary>
    /// The month it's moved in, the user's period named after it.
    /// </summary>
    public BudgetMonth Month => BudgetMonth.Of(MonthStart);

    /// <summary>
    /// The budget it's taken from.
    /// </summary>
    public Guid FromBudgetId { get; private set; }

    /// <summary>
    /// The budget it's given to.
    /// </summary>
    public Guid ToBudgetId { get; private set; }

    /// <summary>
    /// How much, above 0.
    /// </summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// Why, null when they didn't say.
    /// </summary>
    public string? Note { get; private set; }

    /// <summary>
    /// What it does to <paramref name="budgetId"/>'s month. The amount for the budget given it, less it for the one
    /// it's taken from, nothing for any other.
    /// </summary>
    /// <param name="budgetId">The budget.</param>
    public decimal ChangeTo(Guid budgetId)
    {
        if (budgetId == ToBudgetId)
        {
            return Amount;
        }

        if (budgetId == FromBudgetId)
        {
            return -Amount;
        }

        return 0;
    }
}
