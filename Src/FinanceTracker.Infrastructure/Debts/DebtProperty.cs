namespace FinanceTracker.Infrastructure.Debts;

/// <summary>
/// The property a mortgage is on, as the user sees it.
/// </summary>
/// <param name="Name">What it's called.</param>
/// <param name="Value">What it's worth today, payments into it included.</param>
internal sealed record DebtProperty(string Name, decimal Value);
