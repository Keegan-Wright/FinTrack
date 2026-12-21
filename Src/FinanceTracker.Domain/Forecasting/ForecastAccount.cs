namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// An account the forecast follows, with the balance it starts from.
/// </summary>
/// <param name="Id">The account, as the user sees it.</param>
/// <param name="Name">What the account is called.</param>
/// <param name="Balance">Today's balance less what's pending out, see
/// <see cref="OpenBanking.Balances.PendingBalance"/>.
/// For a card, what's owed as a negative amount.</param>
/// <param name="IsSavings">Whether it's a savings account, which safe to spend leaves out.</param>
public sealed record ForecastAccount(Guid Id, string Name, decimal Balance, bool IsSavings);
