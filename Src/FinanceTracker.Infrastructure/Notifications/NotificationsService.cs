using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Notifications;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications.Email;
using FinanceTracker.Infrastructure.Notifications.Webhooks;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainNotificationSettings = FinanceTracker.Domain.Notifications.NotificationSettings;

namespace FinanceTracker.Infrastructure.Notifications;

/// <inheritdoc cref="INotificationsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<INotificationsService>]
public sealed partial class NotificationsService : ServiceBase<NotificationsService>, INotificationsService
{
    /// <summary>
    /// The most a page of notifications holds.
    /// </summary>
    public const int MostAtOnce = 100;

    private readonly TimeProvider _timeProvider;
    private readonly IMailSender _mailSender;
    private readonly INotificationEmails _notificationEmails;
    private readonly IWebhookSender _webhookSender;
    private readonly WebhookSettings _webhookSettings;
    private readonly PublicAddress _publicAddress;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="mailSender">Sends the emails.</param>
    /// <param name="notificationEmails">Writes the notification emails.</param>
    /// <param name="webhookSender">Posts to webhooks.</param>
    /// <param name="webhookSettings">The webhooks' settings.</param>
    /// <param name="publicAddress">The app's address as people reach it.</param>
    /// <param name="notifier">Raises the Debug page's test notifications, debug builds only.</param>
    public NotificationsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<NotificationsService> logger,
        TimeProvider timeProvider, IMailSender mailSender, INotificationEmails notificationEmails,
        IWebhookSender webhookSender, WebhookSettings webhookSettings, PublicAddress publicAddress,
        INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _notifier = notifier;
        _timeProvider = timeProvider;
        _mailSender = mailSender;
        _notificationEmails = notificationEmails;
        _webhookSender = webhookSender;
        _webhookSettings = webhookSettings;
        _publicAddress = publicAddress;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<Notification> GetNotificationsAsync(int take,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await foreach (Domain.Notifications.Notification notification in context.Notifications.OwnedBy(UserId)

                           .Where(static x => x.InApp)
                           .OrderByDescending(static x => x.Created)
                           .Take(Math.Clamp(take, 1, MostAtOnce))
                           .AsAsyncEnumerable()
                           .WithCancellation(cancellationToken))
        {
            yield return NotificationMapper.ToContract(notification);
        }
    }

    /// <inheritdoc/>
    public async Task<int> GetUnreadCountAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return await context.Notifications.OwnedBy(UserId).CountAsync(static x => x.InApp && x.ReadAt == null,
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> MarkReadAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Domain.Notifications.Notification? notification = await context.Notifications.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (notification is null)
        {
            return false;
        }

        notification.MarkRead(_timeProvider.UtcNow);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }

    /// <inheritdoc/>
    public async Task MarkAllReadAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DateTime now = _timeProvider.UtcNow;

        await foreach (Domain.Notifications.Notification notification in context.Notifications.OwnedBy(UserId)

                           .Where(static x => x.InApp && x.ReadAt == null)
                           .AsAsyncEnumerable()
                           .WithCancellation(cancellationToken))
        {
            notification.MarkRead(now);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<NotificationSettings> GetSettingsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainNotificationSettings settings = await FindSettingsAsync(context, cancellationToken)
                                              ?? new DomainNotificationSettings(UserId);

        return await ToContractAsync(context, settings, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<NotificationSettings> ChangeSettingsAsync(ChangeNotificationSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainNotificationSettings stored = await FindOrAddSettingsAsync(context, cancellationToken);
        stored.ShowInAppOnly(settings.InApp.Select(NotificationMapper.ToDomain));
        stored.EmailOnly(settings.Emailed.Select(NotificationMapper.ToDomain));
        stored.WebhookOnly(settings.Webhooked.Select(NotificationMapper.ToDomain));
        stored.PushOnly(settings.Pushed.Select(NotificationMapper.ToDomain));
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "changed", "notification settings");

        return await ToContractAsync(context, stored, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<NotificationSettings> ChangeAlertsAsync(ChangeAlertSettings alerts,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(alerts);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainNotificationSettings stored = await FindOrAddSettingsAsync(context, cancellationToken);

        stored.ChangeAlerts(alerts.BudgetWarningPercent, alerts.BillReminderDays, alerts.LargeTransactionOver);
        stored.ChangeYearInReview(alerts.YearInReviewByTaxYear);
        stored.WatchBalances(await BelowByAccountAsync(context, alerts.LowBalance, cancellationToken));
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "changed", "alerts");

        return await ToContractAsync(context, stored, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<NotificationSettings?> SendTestEmailAsync(CancellationToken cancellationToken)
    {
        if (!_mailSender.IsAvailable)
        {
            return null;
        }

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        UserEmail email = await EmailAsync(context, cancellationToken);

        if (email is not { Address: { } address, IsConfirmed: true })
        {
            return null;
        }

        string? failure = null;

        try
        {
            await _mailSender.SendAsync(await _notificationEmails.TestAsync(address), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Logger.LogTestEmailFailed(exception, UserId);
            failure = MailFailure.Describe(exception);
        }

        DomainNotificationSettings stored = await FindOrAddSettingsAsync(context, cancellationToken);
        stored.RecordEmail(_timeProvider.UtcNow, failure);
        await context.SaveChangesAsync(cancellationToken);

        return await ToContractAsync(context, stored, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<WebhookChange> SetWebhookAsync(SetWebhook webhook, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(webhook);

        Uri url = new(webhook.Url.Trim(), UriKind.Absolute);

        if (WebhookAddresses.RefusalFor(url, _webhookSettings) is { } refusal)
        {
            return new WebhookChange { Refusal = refusal };
        }

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainNotificationSettings stored = await FindOrAddSettingsAsync(context, cancellationToken);
        stored.SetWebhook(url.ToString(), WebhookSignature.NewSecret());
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "set", "webhook");

        return new WebhookChange { Settings = await ToContractAsync(context, stored, cancellationToken) };
    }

    /// <inheritdoc/>
    public async Task<NotificationSettings> RemoveWebhookAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainNotificationSettings? stored = await FindSettingsAsync(context, cancellationToken);

        if (stored is null)
        {
            return await ToContractAsync(context, new DomainNotificationSettings(UserId), cancellationToken);
        }

        stored.RemoveWebhook();
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "removed", "webhook");

        return await ToContractAsync(context, stored, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<NotificationSettings?> ReplaceWebhookSecretAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainNotificationSettings? stored = await FindSettingsAsync(context, cancellationToken);

        if (stored is null || !stored.ReplaceWebhookSecret(WebhookSignature.NewSecret()))
        {
            return null;
        }

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "replaced", "webhook secret");

        return await ToContractAsync(context, stored, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<NotificationSettings?> SendTestWebhookAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainNotificationSettings? stored = await FindSettingsAsync(context, cancellationToken);

        if (stored is not { HasWebhook: true })
        {
            return null;
        }

        string? failure = null;

        try
        {
            await _webhookSender.SendAsync(stored.WebhookUrl!, stored.WebhookSecret!,
                WebhookPayload.Test(_timeProvider.UtcNow, _publicAddress), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            Logger.LogTestWebhookFailed(exception, UserId);
            failure = WebhookFailure.Describe(exception);
        }

        stored.RecordWebhook(_timeProvider.UtcNow, failure);
        await context.SaveChangesAsync(cancellationToken);

        return await ToContractAsync(context, stored, cancellationToken);
    }

    /// <summary>
    /// The user's settings, null when they've never changed them.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<DomainNotificationSettings?> FindSettingsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken) =>
        context.NotificationSettings.OwnedBy(UserId).SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// The user's settings, added when they've never changed them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DomainNotificationSettings> FindOrAddSettingsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        DomainNotificationSettings? stored = await FindSettingsAsync(context, cancellationToken);

        if (stored is not null)
        {
            return stored;
        }

        stored = new DomainNotificationSettings(UserId);
        context.NotificationSettings.Add(stored);

        return stored;
    }

    /// <summary>
    /// The amounts set for the accounts the user sees, their own and those shared with them, others passed over.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="thresholds">The amounts the user set, by account.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, decimal>> BelowByAccountAsync(FinanceTrackerContext context,
        IEnumerable<LowBalanceThreshold> thresholds, CancellationToken cancellationToken)
    {
        AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);

        HashSet<Guid> theirs = (await context.BankAccounts.InView(all).Select(static x => x.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        Dictionary<Guid, decimal> belowByAccount = [];

        foreach (LowBalanceThreshold threshold in thresholds)
        {
            if (theirs.Contains(threshold.AccountId))
            {
                belowByAccount[threshold.AccountId] = threshold.Below;
            }
        }

        return belowByAccount;
    }

    /// <summary>
    /// Each account the user sees by name, saying whose another person's is, with the amount it's watched for.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="settings">The user's notification settings.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<AccountLowBalance>> LowBalanceAsync(FinanceTrackerContext context,
        DomainNotificationSettings settings, CancellationToken cancellationToken)
    {
        Dictionary<Guid, decimal> belowByAccount =
            settings.LowBalanceAlerts.ToDictionary(static x => x.AccountId, static x => x.Below);

        AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);

        List<(Guid Id, string Name)> accounts = (await all.LabelsAsync(context, cancellationToken))
            .Select(static x => (x.Key, x.Value))
            .ToList();

        return accounts
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new AccountLowBalance
            {
                AccountId = x.Id,
                AccountName = x.Name,
                Below = Below(belowByAccount, x.Id)
            })
            .ToList();
    }

    /// <summary>
    /// The amount an account is watched below, null when it isn't.
    /// </summary>
    /// <param name="belowByAccount">The amounts, by account.</param>
    /// <param name="accountId">The account.</param>
    private static decimal? Below(Dictionary<Guid, decimal> belowByAccount, Guid accountId)
    {
        if (belowByAccount.TryGetValue(accountId, out decimal below))
        {
            return below;
        }

        return null;
    }

    /// <summary>
    /// The user's email and whether it's confirmed. None when they have no email.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<UserEmail> EmailAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        UserEmail? email = await context.Users.Where(x => x.Id == UserId)
            .Select(static x => new UserEmail(x.Email, x.EmailConfirmed))
            .SingleOrDefaultAsync(cancellationToken);

        if (email is null || string.IsNullOrWhiteSpace(email.Address))
        {
            return new UserEmail(null, false);
        }

        return email;
    }

    /// <summary>
    /// The settings as the API sends them, with the user's email and how the last sends went.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<NotificationSettings> ToContractAsync(FinanceTrackerContext context,
        DomainNotificationSettings settings, CancellationToken cancellationToken)
    {
        UserEmail email = await EmailAsync(context, cancellationToken);

        return new NotificationSettings
        {
            InApp = settings.InApp.Select(NotificationMapper.ToContract).ToList(),
            Emailed = settings.Emailed.Select(NotificationMapper.ToContract).ToList(),
            EmailAddress = email.Address,
            EmailConfirmed = email.IsConfirmed,
            EmailAvailable = _mailSender.IsAvailable,
            LastEmail = Status(settings.LastEmailAt, settings.LastEmailFailure),
            Webhooked = settings.Webhooked.Select(NotificationMapper.ToContract).ToList(),
            WebhookUrl = settings.WebhookUrl,
            WebhookSecret = settings.WebhookSecret,
            LastWebhook = Status(settings.LastWebhookAt, settings.LastWebhookFailure),
            Pushed = settings.Pushed.Select(NotificationMapper.ToContract).ToList(),
            HasPushDevices = await context.PushDevices.OwnedBy(UserId).AnyAsync(cancellationToken),
            BudgetWarningPercent = settings.BudgetWarningPercent,
            BillReminderDays = settings.BillReminderDays,
            YearInReviewByTaxYear = settings.YearInReviewByTaxYear,
            LargeTransactionOver = settings.LargeTransactionOver,
            LowBalance = await LowBalanceAsync(context, settings, cancellationToken)
        };
    }

    /// <summary>
    /// How the last send went, null when nothing's been sent.
    /// </summary>
    /// <param name="at">When it was sent or tried, null when never.</param>
    /// <param name="failure">Why it failed, null when it was sent.</param>
    private static DeliveryStatus? Status(DateTime? at, string? failure)
    {
        if (at is not { } attempted)
        {
            return null;
        }

        return new DeliveryStatus { At = attempted, Failure = failure };
    }
}
