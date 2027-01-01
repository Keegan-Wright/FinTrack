using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Client.Components.PaydayAllocations;

/// <summary>
/// Transfers shown together, e.g. those to one bank.
/// </summary>
/// <param name="Title">What they have in common.</param>
/// <param name="Transfers">The transfers.</param>
internal sealed record PaydayTransferGroup(string Title, IReadOnlyList<PaydayTransfer> Transfers)
{
    /// <summary>
    /// What they come to.
    /// </summary>
    public decimal Total => Transfers.Sum(static x => x.Amount);
}
