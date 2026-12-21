using System.ComponentModel;

namespace FinanceTracker.Contracts.EmergencyPacks;

/// <summary>
/// What the user adds to their "if something happens to me" pack, saved whole.
/// </summary>
public class SaveEmergencyPack
{
    /// <summary>
    /// Anything else whoever reads it should know, e.g. where the will is kept, null for nothing.
    /// </summary>
    [Description("Anything else whoever reads it should know, e.g. where the will is kept")]
    public string? Notes { get; set; }

    /// <summary>
    /// The people to contact, in the user's order.
    /// </summary>
    [Description("The people to contact, in the user's order")]
    public List<PackContact> Contacts { get; set; } = [];
}
