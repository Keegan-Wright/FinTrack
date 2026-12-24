using FinanceTracker.Contracts.Budgets;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's budgets and how each is going, monthly limits on what their tags cover and one-offs for a
/// trip or a project.
/// </summary>
/// <remarks>
/// What's spent is always worked out from the transactions, in the server's time zone. Methods that look up by id
/// throw <see cref="InvalidOperationException"/> when the id doesn't exist or belongs to another user.
/// </remarks>
public interface IBudgetsService
{
    /// <summary>
    /// How the user's monthly budgets are doing in a month, past, current or future, with what no budget covers. A
    /// budget that hadn't started by then isn't included, nor are one-off budgets, which have no months.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The year or month is out of range.</exception>
    Task<BudgetMonthOverview> GetMonthAsync(int year, int month, CancellationToken cancellationToken);

    /// <summary>
    /// As <see cref="GetMonthAsync(int, int, CancellationToken)"/> gives it, or with everything the user
    /// sees whichever view they chose.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, 1 to 12.</param>
    /// <param name="ignoreView">Whether to include everything, for figures the Just me switch mustn't change, such as
    /// their payday allocation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentOutOfRangeException">The year or month is out of range.</exception>
    Task<BudgetMonthOverview> GetMonthAsync(int year, int month, bool ignoreView,
        CancellationToken cancellationToken);

    /// <summary>
    /// All of the user's monthly budgets, by name. One-off budgets aren't included, see
    /// <see cref="GetOneOffBudgetsAsync"/>.
    /// </summary>
    IAsyncEnumerable<Budget> GetBudgetsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// All of the user's one-off budgets, by name, ended ones included.
    /// </summary>
    IAsyncEnumerable<Budget> GetOneOffBudgetsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// How the user's one-off budgets in their chosen view are doing. Running ones come first, those ending soonest at
    /// the top, then upcoming ones, those starting soonest first, then ended ones, the latest first.
    /// </summary>
    Task<List<OneOffBudgetStatus>> GetOneOffStatusesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// As <see cref="GetOneOffStatusesAsync(CancellationToken)"/> gives them, or with everything the user
    /// sees whichever view they chose.
    /// </summary>
    /// <param name="ignoreView">Whether to include everything, for figures the Just me switch mustn't change, such as
    /// their payday allocation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<OneOffBudgetStatus>> GetOneOffStatusesAsync(bool ignoreView, CancellationToken cancellationToken);

    /// <summary>
    /// The accounts the user can give their own budgets, theirs and those shared with them, cards included, by name.
    /// </summary>
    IAsyncEnumerable<BudgetAccount> GetAccountsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// One of the user's budgets.
    /// </summary>
    /// <exception cref="NotFoundException">The user has no budget with <paramref name="id"/>.</exception>
    Task<Budget> GetBudgetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a budget for the user, a monthly one running from the current month. Validate the request with
    /// <see cref="Validation.SaveBudgetValidator"/> first.
    /// </summary>
    /// <returns>The budget as stored, with its new id.</returns>
    /// <exception cref="InvalidOperationException">A tag isn't the user's.</exception>
    Task<Budget> AddBudgetAsync(SaveBudget budget, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces everything about one of the user's budgets. A new limit applies from the current month on, the months
    /// before keep theirs. Only the name and total of a one-off budget that's ended change, and what it covers once
    /// its tags and accounts have all gone. The rest stays as it was. Validate the request with
    /// <see cref="Validation.SaveBudgetValidator"/> first.
    /// </summary>
    /// <exception cref="InvalidOperationException">The user has no budget with <paramref name="id"/>, a tag isn't
    /// theirs, or it would turn a monthly budget into a one-off or back.</exception>
    Task<Budget> UpdateBudgetAsync(Guid id, SaveBudget budget, CancellationToken cancellationToken);

    /// <summary>
    /// Every move to or from the user's own budgets, newest first.
    /// </summary>
    IAsyncEnumerable<BudgetMove> GetMovesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Moves money from one budget to another in the current month. Both must be running and the user's to change.
    /// Validate the request with <see cref="Validation.MoveBudgetMoneyValidator"/> first.
    /// </summary>
    /// <returns>The move as stored.</returns>
    /// <exception cref="NotFoundException">The user can't see or change one of the budgets.</exception>
    /// <exception cref="InvalidOperationException">One of the budgets hadn't started by this month.</exception>
    Task<BudgetMove> MoveMoneyAsync(MoveBudgetMoney move, CancellationToken cancellationToken);

    /// <summary>
    /// Undoes a move made in the current month, so both budgets have what they had before it.
    /// </summary>
    /// <exception cref="NotFoundException">There's no move with <paramref name="id"/> the user can undo.</exception>
    Task UndoMoveAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes one of the user's budgets. Its transactions keep their tags, and money moved to or from it goes with
    /// it, so the other budgets' months are as if it was never moved.
    /// </summary>
    /// <exception cref="NotFoundException">The user has no budget with <paramref name="id"/>.</exception>
    Task DeleteBudgetAsync(Guid id, CancellationToken cancellationToken);

#if DEBUG
    /// <summary>
    /// The Debug page's test carry-over budget, see <see cref="TestCarryOverBudget"/>. Covers the user's own account
    /// with the most transactions, carries what's left over, and starts <see cref="TestCarryOverBudget.MonthsBack"/>
    /// months before the current one, which the app otherwise never lets a budget do. Deleted as any budget is. Debug
    /// builds only.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The user has no transactions of their own to count.</exception>
    Task<Budget> AddTestCarryOverBudgetAsync(CancellationToken cancellationToken);
#endif
}
