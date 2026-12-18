using System.ComponentModel;
using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.OpenBanking;

namespace FinanceTracker.Client.Common;

/// <summary>
/// UI state shared by the layout and the page inside it, cascaded from the root. Pages set it through
/// <see cref="Pages.PageComponent"/>, the layout listens for changes and shows the loading overlay and sync status.
/// </summary>
/// <remarks>
/// One instance per circuit (each browser tab).
/// </remarks>
public sealed class ApplicationState : INotifyPropertyChanged
{
    /// <summary>
    /// The banks whose accounts the user closed on the accounts page, kept while they move around the app.
    /// </summary>
    public HashSet<string> CollapsedProviders { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Whether the loading overlay covers the page.
    /// </summary>
    public bool Loading
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Covers the page with the loading overlay. Pages call it
    /// through <c>SetLoadingState</c>, components inside them directly.
    /// </summary>
    /// <param name="message">What's happening, under the spinner, null for the default.</param>
    public void ShowLoading(string? message = null)
    {
        LoadingMessage = message;
        Loading = true;
    }

    /// <summary>
    /// Takes the loading overlay away, see <see cref="ShowLoading"/>.
    /// </summary>
    public void HideLoading()
    {
        Loading = false;
        LoadingMessage = null;
    }

    /// <summary>
    /// The text under the loading overlay's spinner.
    /// </summary>
    public string? LoadingMessage
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Whether a sync of the user's accounts has been queued and not yet finished, until the sync notification
    /// arrives.
    /// </summary>
    public bool Syncing
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// How many transactions might be transfers and are waiting for the user, shown in the navigation. Refreshed after
    /// each sync and each decision.
    /// </summary>
    public int TransfersToReview
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// How many repeat payments are suggested as subscriptions and waiting for the user, shown in the navigation.
    /// Refreshed after each sync and each decision.
    /// </summary>
    public int SubscriptionsToReview
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// How many bank connections need their consent renewing soon or already have lapsed, shown in the navigation and
    /// a banner. Refreshed after each sync or renewal.
    /// </summary>
    public int ConnectionsToRenew
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// How many notifications the user hasn't read, shown on the app bar's bell and in the navigation. Refreshed as
    /// the app starts, when one arrives and when they're read.
    /// </summary>
    public int UnreadNotifications
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Sets <see cref="ConnectionsToRenew"/> from the user's connections, counting those not
    /// <see cref="ConsentState.Active"/> that the user hasn't paused.
    /// </summary>
    /// <param name="connections">The user's bank connections.</param>
    public void CountConnectionsToRenew(IEnumerable<BankConnectionSummary> connections) =>
        ConnectionsToRenew = connections.Count(static x => !x.SyncPaused && x.ConsentState != ConsentState.Active);

    /// <summary>
    /// Raised once a background sync has finished and the layout has refreshed its own counts, so the page showing
    /// can refresh what it shows, see <see cref="Pages.PageComponent"/>.
    /// </summary>
    public event Func<Task>? Synced;

    /// <summary>
    /// Raises <see cref="Synced"/>, waiting for each page's refresh in turn.
    /// </summary>
    public async Task NotifySyncedAsync()
    {
        if (Synced is not { } synced)
        {
            return;
        }

        foreach (Func<Task> handler in synced.GetInvocationList().Cast<Func<Task>>())
        {
            await handler();
        }
    }

    /// <summary>
    /// The user switched between Including household and Just me, so the page showing refreshes what it shows as it
    /// does after a sync, see <see cref="Synced"/>.
    /// </summary>
    public Task NotifyViewChangedAsync() => NotifySyncedAsync();

    /// <summary>
    /// Raised when a property actually changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Raises <see cref="PropertyChanged"/>.
    /// </summary>
    /// <param name="propertyName">The property that changed.</param>
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
