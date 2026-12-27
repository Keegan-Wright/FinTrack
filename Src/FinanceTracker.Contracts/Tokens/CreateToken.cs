namespace FinanceTracker.Contracts.Tokens;

/// <summary>
/// A new personal access token for another app or script, read only unless it can make changes.
/// </summary>
public sealed class CreateToken
{
    /// <summary>
    /// What it's for, so the user can tell their tokens apart.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// How long it lasts.
    /// </summary>
    public TokenExpiry Expiry { get; set; } = TokenExpiry.NinetyDays;

    /// <summary>
    /// The user's password, as a token reaches their data without two-factor sign in or a passkey. Empty for someone
    /// who confirms through the identity provider instead.
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Whether it can also make a few small changes. It can tag and note transactions, say which bill one pays and
    /// start a sync of the user's own accounts.
    /// </summary>
    public bool CanMakeChanges { get; set; }
#if FINTRACK_AI

    /// <summary>
    /// Whether it's for AI clients through MCP, which is all it can then be used for. Only in the AI build.
    /// </summary>
    public bool ForAiClients { get; set; }
#endif
}
