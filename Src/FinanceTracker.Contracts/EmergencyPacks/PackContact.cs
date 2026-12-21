using System.ComponentModel;

namespace FinanceTracker.Contracts.EmergencyPacks;

/// <summary>
/// Someone to get in touch with if something happens to the user, e.g. their solicitor.
/// </summary>
public class PackContact
{
    /// <summary>
    /// Who they are.
    /// </summary>
    [Description("Who they are")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// What they are to the user, e.g. Executor, null for not said.
    /// </summary>
    [Description("What they are to the user, e.g. Executor")]
    public string? Role { get; set; }

    /// <summary>
    /// Their phone number, null for not said.
    /// </summary>
    [Description("Their phone number")]
    public string? Phone { get; set; }

    /// <summary>
    /// Their email address, null for not said.
    /// </summary>
    [Description("Their email address")]
    public string? Email { get; set; }
}
