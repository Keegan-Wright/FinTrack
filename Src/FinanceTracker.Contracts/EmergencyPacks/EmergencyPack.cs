namespace FinanceTracker.Contracts.EmergencyPacks;

/// <summary>
/// What the user has added to their "if something happens to me" pack, and when they last made it.
/// </summary>
public class EmergencyPack
{
    /// <summary>
    /// Anything else whoever reads it should know, e.g. where the will is kept, null for nothing.
    /// </summary>
    public string? Notes { get; init; }

    /// <summary>
    /// The people to contact, in the user's order.
    /// </summary>
    public List<PackContact> Contacts { get; init; } = [];

    /// <summary>
    /// The day the user last made it, null for never.
    /// </summary>
    public DateOnly? LastMadeOn { get; init; }

    /// <summary>
    /// The day the user is reminded to make it again, null until they've made one.
    /// </summary>
    public DateOnly? RemindOn { get; init; }
}
