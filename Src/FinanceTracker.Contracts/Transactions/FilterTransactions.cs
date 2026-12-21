using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// Which transactions to list or report on, shared by the transactions page and every report. Every filter is
/// optional, empty matches everything.
/// </summary>
public class FilterTransactions
{
    /// <summary>
    /// Only these accounts.
    /// </summary>
    [Description("List of account identifiers to filter transactions")]
    public IReadOnlyList<Guid>? AccountIds { get; init; } = [];

    /// <summary>
    /// Only these bank connections, see <see cref="TransactionProviderFilter.ProviderId"/>.
    /// </summary>
    [Description("List of banking provider identifiers to filter transactions")]
    public IReadOnlyList<Guid>? ProviderIds { get; init; } = [];

    /// <summary>
    /// Only these provider categories, matched exactly.
    /// </summary>
    [Description("List of transaction categories to filter transactions")]
    public IReadOnlyList<string>? Categories { get; init; } = [];

    /// <summary>
    /// Only these transaction types, <c>Debit</c> or <c>Credit</c>.
    /// <remarks>Casing ignored.</remarks>
    /// </summary>
    [Description("List of transaction types to filter transactions")]
    public IReadOnlyList<string>? Types { get; init; } = [];

    /// <summary>
    /// Only transactions whose description or note contains this.
    /// <remarks>Casing ignored.</remarks>
    /// </summary>
    [Description("Search term to filter transactions by description or other text fields")]
    public string? SearchTerm { get; init; }

    /// <summary>
    /// Only transactions at or after this time.
    /// </summary>
    [Description("Start date for filtering transactions")]
    public DateTime? FromDate { get; init; }

    /// <summary>
    /// Only transactions at or before this time.
    /// </summary>
    [Description("End date for filtering transactions")]
    public DateTime? ToDate { get; init; }

    /// <summary>
    /// Only transactions with at least one of these tags (provider or custom classifications).
    /// </summary>
    [Description("List of tags to filter transactions")]
    public IReadOnlyList<string>? Tags { get; init; } = [];

    /// <summary>
    /// Only transactions paying one of these bills, subscriptions included.
    /// </summary>
    [Description("Only transactions paying one of these bills")]
    public IReadOnlyList<Guid>? BillIds { get; init; } = [];

    /// <summary>
    /// Only transactions paying off one of these debts.
    /// </summary>
    [Description("Only transactions paying off one of these debts")]
    public IReadOnlyList<Guid>? DebtIds { get; init; } = [];

    /// <summary>
    /// Only transactions counting towards one of these savings goals. Those on its account, or with one of its tags
    /// from the day it tracks from.
    /// </summary>
    [Description("Only transactions counting towards one of these savings goals")]
    public IReadOnlyList<Guid>? SavingsGoalIds { get; init; } = [];

    /// <summary>
    /// Only transactions in these currencies, by ISO code, e.g. EUR.
    /// </summary>
    [Description("Only transactions in these currencies, by ISO code, e.g. EUR")]
    public IReadOnlyList<string>? Currencies { get; init; } = [];
}
