using System.ComponentModel;

namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// Finishes connecting banks after the user consents on the provider's page.
/// </summary>
public class AddVendor
{
    /// <summary>
    /// The code the provider's consent page hands back.
    /// </summary>
    [Description("Access code received from the banking provider for authentication")]
    public required string AccessCode { get; init; }

    /// <summary>
    /// The <c>state</c> the bank sent back with the code. It has to match the sign in the user started, so a code from
    /// someone else's sign in can't be slipped in. Null when the user pasted the code in themselves.
    /// </summary>
    [Description("The state sent back with the access code, null when the code was pasted in")]
    public string? State { get; init; }
}
