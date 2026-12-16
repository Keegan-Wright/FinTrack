namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// A transaction already in the account an import is for, as it's matched against.
/// </summary>
/// <param name="Id">Its id.</param>
/// <param name="ExternalId">The bank's id for it, or the import's for an imported row.</param>
/// <param name="Date">Its day, where the user is.</param>
/// <param name="Amount">How much it was, negative for money going out.</param>
/// <param name="Description">Its description.</param>
/// <param name="OtherNames">The merchant or counterparty the bank named, when it did.</param>
internal sealed record ExistingTransaction(
    Guid Id,
    string ExternalId,
    DateOnly Date,
    decimal Amount,
    string Description,
    IReadOnlyList<string> OtherNames);
