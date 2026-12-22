#if DEBUG
using System.Text.RegularExpressions;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using ContractKind = FinanceTracker.Contracts.Notifications.NotificationKind;
using DomainKind = FinanceTracker.Domain.Notifications.NotificationKind;

namespace FinanceTracker.Infrastructure.Notifications;

// The Debug page's test notifications, debug builds only
public sealed partial class NotificationsService
{
    /// <summary>
    /// What each test notification's key starts with, so they're found again to remove.
    /// </summary>
    private const string TestKeyPrefix = "debug-test:";

    /// <inheritdoc/>
    public async Task<int> SendTestNotificationsAsync(ContractKind? kind, CancellationToken cancellationToken)
    {
        IEnumerable<DomainKind> kinds = Enum.GetValues<DomainKind>();

        if (kind is { } only)
        {
            kinds = kinds.Where(x => NotificationMapper.ToContract(x) == only);
        }

        int raised = 0;

        foreach (DomainKind each in kinds)
        {
            string name = WordsOf(each);
            string key = $"{TestKeyPrefix}{each}:{Guid.NewGuid():N}";

            bool wasRaised = await _notifier.NotifyAsync(each, key, $"Test {name} notification",
                $"How a {name} notification looks, sent from the Debug page.", "Debug", cancellationToken);

            if (wasRaised)
            {
                raised++;
            }
        }

        return raised;
    }

    /// <inheritdoc/>
    public async Task<int> RemoveTestNotificationsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return await context.Notifications.OwnedBy(UserId)
            .Where(static x => x.Key.StartsWith(TestKeyPrefix))
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// A kind's name as words, e.g. <c>consent ending soon</c>.
    /// </summary>
    /// <param name="kind">The kind.</param>
    private static string WordsOf(DomainKind kind) =>
        CapitalLetters().Replace(kind.ToString(), " $0").Trim().ToLowerInvariant();

    /// <summary>
    /// Each capital letter, where a new word starts.
    /// </summary>
    [GeneratedRegex("[A-Z]")]
    private static partial Regex CapitalLetters();
}
#endif
