using System.ComponentModel;

namespace FinanceTracker.Contracts.EmergencyPacks;

/// <summary>
/// Asks for the "if something happens to me" pack, a PDF in a zip, encrypted when a password is given.
/// </summary>
public class ExportEmergencyPack
{
    /// <summary>
    /// The password to encrypt the zip with, null for a plain zip.
    /// </summary>
    [Description("The password to encrypt the zip with, or null for a plain zip")]
    public string? Password { get; set; }

    /// <summary>
    /// The password typed again.
    /// </summary>
    [Description("The password typed again")]
    public string? ConfirmPassword { get; set; }
}
