using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Client.Components.PaydayAllocations;

/// <summary>
/// Someone in the household as the dialog edits them, whether they pay in or not.
/// </summary>
/// <param name="person">Who they are.</param>
/// <param name="payer">How they pay in now, null when they don't.</param>
internal sealed class AllocationPayerChoice(PaydayPersonChoice person, PaydayPayer? payer)
{
    /// <summary>
    /// Who they are.
    /// </summary>
    public PaydayPersonChoice Person { get; } = person;

    /// <summary>
    /// Whether they pay in.
    /// </summary>
    public bool PaysIn { get; set; } = payer is not null;

    /// <summary>
    /// The account they're paid into, null when FinTrack doesn't see it. Where their pay was seen until chosen.
    /// </summary>
    public Guid? AccountId { get; set; } = payer is null ? person.AccountId : payer.AccountId;

    /// <summary>
    /// What they keep back, null for nothing.
    /// </summary>
    public decimal? Kept { get; set; } = payer?.Kept;
}
