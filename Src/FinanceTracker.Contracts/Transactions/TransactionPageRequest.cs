using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// One page of the transactions matching <see cref="Filter"/>, for a list too long to send whole.
/// </summary>
public class TransactionPageRequest
{
    /// <summary>
    /// The most transactions a page can have.
    /// </summary>
    public const int MaxPageSize = 200;

    /// <summary>
    /// Which transactions.
    /// </summary>
    [Description("Which transactions")]
    public FilterTransactions Filter { get; init; } = new();

    /// <summary>
    /// The page, counted from 0.
    /// </summary>
    [Description("The page, counted from 0")]
    public int Page { get; init; }

    /// <summary>
    /// How many transactions a page has, up to <see cref="MaxPageSize"/>.
    /// </summary>
    [Description("How many transactions a page has")]
    public int PageSize { get; init; } = 50;

    /// <summary>
    /// How to sort them, the first first. Newest first when there are none, and newest first among any the sorts
    /// leave tied.
    /// </summary>
    [Description("How to sort them, newest first when empty")]
    public IReadOnlyList<TransactionSort> Sorts { get; init; } = [];
}
