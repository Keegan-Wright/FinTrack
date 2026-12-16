using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// A transaction already here that a row of an import file could be.
/// </summary>
/// <param name="Row">The row's place in the file's rows, counted from 0.</param>
/// <param name="Transaction">The transaction.</param>
/// <param name="Kind">How sure it is.</param>
/// <param name="DaysApart">How many days apart they are.</param>
internal sealed record ImportMatchCandidate(int Row, ExistingTransaction Transaction, ImportMatchKind Kind,
    int DaysApart);
