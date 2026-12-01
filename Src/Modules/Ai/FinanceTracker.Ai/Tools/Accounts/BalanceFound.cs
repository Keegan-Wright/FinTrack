namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// An account's balance at the end of a day.
/// </summary>
/// <param name="Account">The account.</param>
/// <param name="Bank">The bank it's with.</param>
/// <param name="Date">The day.</param>
/// <param name="Balance">The balance, for a card what's owed as a negative amount.</param>
/// <param name="Currency">Its currency code.</param>
/// <param name="IsApproximate">Whether it was worked out from transactions rather than given by the bank.</param>
public sealed record BalanceFound(string Account, string Bank, DateOnly Date, decimal Balance, string Currency,
    bool IsApproximate);
