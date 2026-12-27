using FinanceTracker.Domain.Identity;
using FinanceTracker.Infrastructure.Account.Email;

namespace FinanceTracker.Components.Account;

/// <summary>
/// Emails the user when how they sign in changes, so a change they didn't make doesn't go unnoticed. Only to a
/// confirmed email, and never failing the change. One that can't be sent is logged. There's no cancellation token on
/// purpose. The change is already saved when it's sent, so it goes even if the request that made it is cancelled.
/// The mail server's timeout stops it hanging.
/// </summary>
public interface ISecurityEmails
{
    /// <summary>
    /// Two-factor sign in was turned on for <paramref name="user"/>.
    /// </summary>
    /// <param name="user">The user.</param>
    Task TwoFactorOnAsync(FinanceTrackerUser user);

    /// <summary>
    /// Two-factor sign in was turned off for <paramref name="user"/>.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="cause">How it was turned off.</param>
    Task TwoFactorOffAsync(FinanceTrackerUser user, TwoFactorOffCause cause);

    /// <summary>
    /// New recovery codes were made for <paramref name="user"/>.
    /// </summary>
    /// <param name="user">The user.</param>
    Task RecoveryCodesMadeAsync(FinanceTrackerUser user);

    /// <summary>
    /// A passkey called <paramref name="name"/> was added for <paramref name="user"/>.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="name">The passkey's name.</param>
    Task PasskeyAddedAsync(FinanceTrackerUser user, string name);

    /// <summary>
    /// <paramref name="user"/>'s passkey called <paramref name="name"/> was removed.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="name">The passkey's name.</param>
    Task PasskeyRemovedAsync(FinanceTrackerUser user, string name);

    /// <summary>
    /// An admin removed all <paramref name="user"/>'s passkeys.
    /// </summary>
    /// <param name="user">The user.</param>
    Task PasskeysRemovedByAdminAsync(FinanceTrackerUser user);

    /// <summary>
    /// A personal access token called <paramref name="name"/> was made for <paramref name="user"/>.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="name">The token's name.</param>
    /// <param name="canMakeChanges">Whether it can make changes, not only read.</param>
    Task TokenCreatedAsync(FinanceTrackerUser user, string name, bool canMakeChanges);

    /// <summary>
    /// <paramref name="user"/>'s personal access token called <paramref name="name"/> was revoked.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="name">The token's name.</param>
    Task TokenRevokedAsync(FinanceTrackerUser user, string name);

    /// <summary>
    /// An admin revoked all <paramref name="user"/>'s API tokens.
    /// </summary>
    /// <param name="user">The user.</param>
    Task TokensRevokedByAdminAsync(FinanceTrackerUser user);
}
