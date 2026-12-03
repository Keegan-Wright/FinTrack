using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// What a page of transactions can be sorted by, see <see cref="TransactionSort"/>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TransactionSortColumn>))]
public enum TransactionSortColumn
{
    /// <summary>
    /// When it happened.
    /// </summary>
    Date,

    /// <summary>
    /// The description the user sees.
    /// </summary>
    Description,

    /// <summary>
    /// The account's name.
    /// </summary>
    Account,

    /// <summary>
    /// The bank's category.
    /// </summary>
    Category,

    /// <summary>
    /// The amount, money out first going up.
    /// </summary>
    Amount
}
