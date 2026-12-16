using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// How an imported file was read, kept with its import so the next file of the same kind into the same account reads
/// the same way.
/// </summary>
/// <param name="Format">What kind of file it was.</param>
/// <param name="Options">How it was read.</param>
internal sealed record ImportReadAs(ImportFormat Format, ImportOptions Options);
