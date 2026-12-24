using FinanceTracker.Contracts.Debts;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's debts, what each owes and when it's forecast to be paid off.
/// </summary>
/// <remarks>
/// What's owed is always worked out, from the payments linked to a debt with interest added monthly, or from its
/// linked account's balance. Methods that look up by id throw <see cref="InvalidOperationException"/> when the id
/// doesn't exist or belongs to another user.
/// </remarks>
public interface IDebtsService
{
    /// <summary>
    /// All of the user's debts, by name.
    /// </summary>
    IAsyncEnumerable<Debt> GetDebtsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// One of the user's debts with its payments and what it owed over time.
    /// </summary>
    /// <exception cref="NotFoundException">The user has no debt with <paramref name="id"/>.</exception>
    Task<DebtDetail> GetDebtAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a debt. Validate the request with <see cref="Validation.SaveDebtValidator"/> first.
    /// </summary>
    /// <returns>The debt as stored, with its new id.</returns>
    /// <exception cref="InvalidOperationException">The account isn't the user's.</exception>
    /// <exception cref="NameTakenException">The user already has a debt called that, paid off or not, in any case.
    /// </exception>
    Task<Debt> AddDebtAsync(SaveDebt debt, CancellationToken cancellationToken);

    /// <summary>
    /// Changes one of the user's debts. Validate the request with <see cref="Validation.SaveDebtValidator"/> first.
    /// </summary>
    /// <exception cref="InvalidOperationException">The user has no debt with <paramref name="id"/>, or the account
    /// isn't theirs.</exception>
    /// <exception cref="NameTakenException">The user already has another debt called that, paid off or not, in any
    /// case.</exception>
    Task<Debt> UpdateDebtAsync(Guid id, SaveDebt debt, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes one of the user's debts. Its payments pay off nothing, and rules that paid it off no longer do.
    /// </summary>
    /// <exception cref="NotFoundException">The user has no debt with <paramref name="id"/>.</exception>
    Task DeleteDebtAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// When one of the user's debts would be paid off paying <paramref name="oneOffPayment"/> today and
    /// <paramref name="monthlyPayment"/> a month from today instead, to compare with its forecast.
    /// </summary>
    /// <param name="id">The debt.</param>
    /// <param name="monthlyPayment">What would be paid each month.</param>
    /// <param name="oneOffPayment">What would be paid off today on top, 0 for nothing.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user has no debt with <paramref name="id"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="monthlyPayment"/> isn't more than 0, or
    /// <paramref name="oneOffPayment"/> is below 0.</exception>
    Task<DebtForecast> ForecastAsync(Guid id, decimal monthlyPayment, decimal oneOffPayment,
        CancellationToken cancellationToken);

    /// <summary>
    /// When the user is debt free paying the highest rate first, the smallest balance first, and each debt as it is
    /// now. Covers the debts in their view still owing, mortgages only when the settings say.
    /// </summary>
    /// <param name="tryOut">Settings to try without saving, null for the saved ones. Validate them with
    /// <see cref="Validation.DebtPayoffSettingsValidator"/> first.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<DebtPayoffPlan> GetPayoffPlanAsync(DebtPayoffSettings? tryOut, CancellationToken cancellationToken);

    /// <summary>
    /// As <see cref="GetPayoffPlanAsync(DebtPayoffSettings?, CancellationToken)"/> gives it, or for every debt the
    /// user sees whichever view they chose.
    /// </summary>
    /// <param name="tryOut">Settings to try without saving, null for the saved ones.</param>
    /// <param name="ignoreView">Whether to include everything, for figures the Just me switch mustn't change, such as
    /// their payday allocation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<DebtPayoffPlan> GetPayoffPlanAsync(DebtPayoffSettings? tryOut, bool ignoreView,
        CancellationToken cancellationToken);

    /// <summary>
    /// Saves the user's chosen payoff plan, and gives it as it now is. Validate the settings with
    /// <see cref="Validation.DebtPayoffSettingsValidator"/> first.
    /// </summary>
    /// <param name="settings">The plan they chose.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<DebtPayoffPlan> SavePayoffSettingsAsync(DebtPayoffSettings settings, CancellationToken cancellationToken);

    /// <summary>
    /// The user says which debt a transaction pays off, or that it pays none. Rules leave it alone after.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user has no transaction with
    /// <paramref name="transactionId"/>, or no debt with <see cref="PayDebt.DebtId"/>.</exception>
    Task<Transactions.Transaction> PayDebtAsync(Guid transactionId, PayDebt payment,
        CancellationToken cancellationToken);
}
