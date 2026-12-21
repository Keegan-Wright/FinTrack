using FinanceTracker.Domain.Identity;
using FinanceTracker.Infrastructure.Account.Email;
using FinanceTracker.Infrastructure.Notifications.Email;
using Microsoft.AspNetCore.Identity;

namespace FinanceTracker.Components.Account;

/// <summary>
/// Sends Identity's account emails through <see cref="IMailSender"/>, see <see cref="IAccountEmails"/>. Without a
/// mail server nothing is sent, and the pages that need email say so instead of offering it. A failure to send
/// throws, for the page to decide what the user is told.
/// </summary>
public sealed class IdentityEmailSender : IEmailSender<FinanceTrackerUser>
{
    private readonly IMailSender _mailSender;
    private readonly IAccountEmails _accountEmails;
    private readonly ILogger<IdentityEmailSender> _logger;

    /// <param name="mailSender">Sends the emails.</param>
    /// <param name="accountEmails">Writes the account emails.</param>
    /// <param name="logger">Its logger.</param>
    public IdentityEmailSender(IMailSender mailSender, IAccountEmails accountEmails,
        ILogger<IdentityEmailSender> logger)
    {
        _mailSender = mailSender;
        _accountEmails = accountEmails;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task SendConfirmationLinkAsync(FinanceTrackerUser user, string email, string confirmationLink)
    {
        if (CanSend(user))
        {
            await _mailSender.SendAsync(await _accountEmails.ConfirmEmailAsync(email, new Uri(confirmationLink)),
                CancellationToken.None);
        }
    }

    /// <inheritdoc/>
    public async Task SendPasswordResetLinkAsync(FinanceTrackerUser user, string email, string resetLink)
    {
        if (CanSend(user))
        {
            await _mailSender.SendAsync(await _accountEmails.ResetPasswordAsync(email, new Uri(resetLink)),
                CancellationToken.None);
        }
    }

    /// <summary>
    /// Only for Identity's own API, which FinTrack doesn't map; its pages send links.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="email">Their email.</param>
    /// <param name="resetCode">The reset code.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public Task SendPasswordResetCodeAsync(FinanceTrackerUser user, string email, string resetCode) =>
        throw new NotSupportedException("FinTrack sends password reset links, not codes.");

    /// <summary>
    /// Whether there's a mail server to send through. Logs the email being skipped when there isn't.
    /// </summary>
    /// <param name="user">Who the email is for.</param>
    private bool CanSend(FinanceTrackerUser user)
    {
        if (_mailSender.IsAvailable)
        {
            return true;
        }

        _logger.LogAccountEmailSkipped(user.Id);

        return false;
    }
}
