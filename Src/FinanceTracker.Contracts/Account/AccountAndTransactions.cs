using System.ComponentModel;

namespace FinanceTracker.Contracts.Account;

/// <summary>
/// One of the user's bank accounts with its latest balance and newest transactions.
/// </summary>
public class AccountAndTransactions
{
    /// <summary>
    /// The account's id.
    /// </summary>
    [Description("The account's id")]
    public Guid AccountId { get; init; }

    /// <summary>
    /// The account's name as the bank reports it.
    /// </summary>
    [Description("Name of the account")]
    public required string AccountName { get; init; }

    /// <summary>
    /// Who shares the account with the user, their first and last name, null when it's their own.
    /// </summary>
    public string? SharedBy { get; init; }

    /// <summary>
    /// Who else connected it, when it's a joint account the two of them merged, their first and last name. Null
    /// otherwise.
    /// </summary>
    public string? JointWith { get; init; }

    /// <summary>
    /// The bank the account is with, as its connection is named, e.g. <c>Monzo</c>.
    /// </summary>
    [Description("The bank the account is with")]
    public required string ProviderName { get; init; }

    /// <summary>
    /// The bank's logo, an SVG image.
    /// </summary>
    [Description("Account logo in byte array format")]
    public required byte[] Logo { get; init; }

    /// <summary>
    /// The bank's account type, e.g. <c>TRANSACTION</c> or <c>SAVINGS</c>, or <c>CREDIT_CARD</c> for a card.
    /// </summary>
    [Description("Type of the account")]
    public required string AccountType { get; init; }

    /// <summary>
    /// Whether it counts as a savings account, as the user chose or else as <see cref="AccountType"/> says.
    /// </summary>
    [Description("Whether it counts as a savings account")]
    public bool IsSavings { get; init; }

    /// <summary>
    /// Whether the user can change <see cref="IsSavings"/> and <see cref="IsIsa"/>, only for their own accounts that
    /// aren't cards.
    /// </summary>
    [Description("Whether the user can change whether it counts as savings")]
    public bool CanChangeSavings { get; init; }

    /// <summary>
    /// Whether the user marked it as an ISA, for their tax year.
    /// </summary>
    [Description("Whether it's an ISA")]
    public bool IsIsa { get; init; }

    /// <summary>
    /// The account's ISO currency code, e.g. GBP, which its balances and transactions are in.
    /// </summary>
    [Description("The account's currency code, e.g. GBP, which its balances and transactions are in")]
    public string Currency { get; init; } = string.Empty;

    /// <summary>
    /// The balance at the last sync, in the account's currency. 0 if the balance hasn't synced. For a card, what's
    /// owed as a negative amount.
    /// </summary>
    [Description("Current balance of the account")]
    public required decimal AccountBalance { get; init; }

    /// <summary>
    /// What can be spent at the last sync, in the account's currency. 0 if the balance
    /// hasn't synced.
    /// </summary>
    [Description("Available balance in the account")]
    public required decimal AvailableBalance { get; init; }

    /// <summary>
    /// The money still pending out of it, as a positive amount, 0 when nothing is pending.
    /// </summary>
    [Description("Money still pending out of the account, as a positive amount")]
    public decimal PendingOut { get; init; }

    /// <summary>
    /// <see cref="AccountBalance"/> less <see cref="PendingOut"/>, what's left once pending payments go. Pending money
    /// in isn't added until it settles.
    /// </summary>
    [Description("The balance less money still pending out")]
    public decimal BalanceAfterPending { get; init; }

    /// <summary>
    /// A card's last digits, null for an account or when the bank doesn't say.
    /// </summary>
    [Description("Last digits of the card number, for cards")]
    public string? CardEnding { get; init; }

    /// <summary>
    /// A card's credit limit at the last sync, null for an account or when the bank doesn't say.
    /// </summary>
    [Description("Credit limit, for cards")]
    public decimal? CreditLimit { get; init; }

    /// <summary>
    /// The account's transactions.
    /// </summary>
    [Description("List of transactions for the account")]
    public IReadOnlyList<AccountTransaction>? Transactions { get; init; }
}
