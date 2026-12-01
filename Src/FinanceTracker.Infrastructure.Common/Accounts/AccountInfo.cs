namespace FinanceTracker.Infrastructure.Common.Accounts;

/// <summary>
/// An account or card the user sees.
/// </summary>
public sealed record AccountInfo
{
    /// <summary>
    /// The account's id.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The bank connection it comes through.
    /// </summary>
    public required Guid ConnectionId { get; init; }

    /// <summary>
    /// The name its bank gives it. Accounts can share one.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The bank it's with.
    /// </summary>
    public required string Bank { get; init; }

    /// <summary>
    /// Whether it's a card.
    /// </summary>
    public required bool IsCard { get; init; }

    /// <summary>
    /// What the bank says it is, e.g. <c>SAVINGS</c>.
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// Its currency code, e.g. GBP.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    /// The balance at the last sync, for a card what's owed as a negative amount. Null until it's synced.
    /// </summary>
    public decimal? Balance { get; init; }

    /// <summary>
    /// What can be spent at the last sync, for a card the credit left. Null until it's synced.
    /// </summary>
    public decimal? Available { get; init; }

    /// <summary>
    /// When the bank worked out the balance, null until it's synced.
    /// </summary>
    public DateTime? BalanceAsOf { get; init; }

    /// <summary>
    /// A card's credit limit, null for an account or when the bank doesn't say.
    /// </summary>
    public decimal? CreditLimit { get; init; }

    /// <summary>
    /// A card's last digits, null for an account or when the bank doesn't say.
    /// </summary>
    public string? CardEnding { get; init; }

    /// <summary>
    /// The first and last name of whoever shares it with the user, null when it's their own.
    /// </summary>
    public string? SharedBy { get; init; }

    /// <summary>
    /// The first and last name of who it's joint with, null unless it's a joint account the two of them merged.
    /// </summary>
    public string? JointWith { get; init; }
}
