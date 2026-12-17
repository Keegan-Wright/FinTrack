namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// One of an account's balances.
/// </summary>
public sealed record EnableBankingBalance
{
    /// <summary>
    /// The bank's name for it.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// How much.
    /// </summary>
    public required EnableBankingAmount BalanceAmount { get; init; }

    /// <summary>
    /// Which balance it is, e.g. <c>CLBD</c> closing booked or <c>ITAV</c> interim available.
    /// </summary>
    public required string BalanceType { get; init; }

    /// <summary>
    /// When it last changed.
    /// </summary>
    public DateTimeOffset? LastChangeDateTime { get; init; }

    /// <summary>
    /// The day it's for.
    /// </summary>
    public DateOnly? ReferenceDate { get; init; }
}
