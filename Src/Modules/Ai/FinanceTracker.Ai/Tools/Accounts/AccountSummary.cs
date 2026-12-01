namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// One of the user's accounts or cards.
/// </summary>
/// <param name="Id">Its id, for the other tools' account filters.</param>
/// <param name="Name">Its name. Accounts can share one.</param>
/// <param name="Bank">The bank it's with.</param>
/// <param name="Type">What the bank says it is, such as SAVINGS.</param>
/// <param name="Currency">Its currency code.</param>
/// <param name="Balance">Its balance, for a card what's owed as a negative amount. Null when it isn't known.</param>
/// <param name="Available">What can be spent, for a card the credit left. Null when it isn't known.</param>
/// <param name="BalanceOn">The day the balance is from, null when it isn't known.</param>
/// <param name="CreditLimit">A card's credit limit, if known.</param>
/// <param name="CardEnding">A card's last digits, if known.</param>
/// <param name="SharedBy">Who shares it with the user, null when it's their own.</param>
/// <param name="JointWith">Who it's joint with, if anyone.</param>
public sealed record AccountSummary(Guid Id, string Name, string Bank, string Type, string Currency, decimal? Balance,
    decimal? Available, DateOnly? BalanceOn, decimal? CreditLimit, string? CardEnding, string? SharedBy,
    string? JointWith);
