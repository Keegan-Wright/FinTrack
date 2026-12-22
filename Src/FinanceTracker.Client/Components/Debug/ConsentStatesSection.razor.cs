using System.Globalization;
using FinanceTracker.Contracts.OpenBanking;
using Microsoft.JSInterop;
using MudBlazor;

namespace FinanceTracker.Client.Components.Debug;

/// <summary>
/// The user's own bank connections' consent moved to ending soon or ended, on the Debug page.
/// </summary>
public sealed partial class ConsentStatesSection
{
    /// <summary>
    /// How many days from now ending soon moves the end to, inside the week the warnings start.
    /// </summary>
    private const int EndingSoonDays = 5;

    /// <summary>
    /// What a connection's kept end dates are stored under in this browser, before its id.
    /// </summary>
    private const string StorageKeyPrefix = "ft-debug-consent:";

    private List<BankConnectionSummary>? _connections;

    /// <summary>
    /// The real end dates kept for each connection moved, by aggregator.
    /// </summary>
    private readonly Dictionary<Guid, List<MoveTestConsentEnd>> _kept = [];

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The kept dates are in the browser, which prerendering can't reach
        if (!firstRender)
        {
            return;
        }

        await LoadAsync();
        StateHasChanged();
    }

    /// <summary>
    /// Loads the connections and the end dates kept for them.
    /// </summary>
    private async Task LoadAsync()
    {
        try
        {
            _connections = await OpenBankingService.GetConnectionsAsync(ComponentCancellation)
                .ToListAsync(ComponentCancellation);

            _kept.Clear();

            foreach (BankConnectionSummary connection in _connections)
            {
                string? stored = await JsRuntime.InvokeAsync<string?>("localStorage.getItem", ComponentCancellation,
                    StorageKeyOf(connection));

                if (stored is not null)
                {
                    _kept[connection.ConnectionId] = Parse(stored);
                }
            }

            ApplicationState.CountConnectionsToRenew(_connections);
        }
        catch (Exception) when (!ComponentCancellation.IsCancellationRequested)
        {
            _connections = [];
            Snackbar.Add("Couldn't load your connections, reload the page to try again", Severity.Warning);
        }
    }

    /// <summary>
    /// Moves each of a connection's consents to end <paramref name="fromNow"/>, keeping the real dates first.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <param name="fromNow">How long from now they end, negative for ended.</param>
    private async Task MoveAsync(BankConnectionSummary connection, TimeSpan fromNow)
    {
        ApplicationState.ShowLoading("Moving the access end");

        try
        {
            // Kept once, so moving again doesn't keep a test date as the real one
            if (!_kept.ContainsKey(connection.ConnectionId))
            {
                List<MoveTestConsentEnd> real = connection.Authorisations
                    .Select(static x => new MoveTestConsentEnd
                    {
                        Aggregator = x.Aggregator,
                        ConsentExpiresAt = x.ConsentExpiresAt
                    })
                    .ToList();

                await JsRuntime.InvokeVoidAsync("localStorage.setItem", ComponentCancellation,
                    StorageKeyOf(connection), Format(real));

                _kept[connection.ConnectionId] = real;
            }

            DateTime endsAt = TimeProvider.GetUtcNow().UtcDateTime + fromNow;

            foreach (BankAuthorisationSummary authorisation in connection.Authorisations)
            {
                MoveTestConsentEnd change = new()
                {
                    Aggregator = authorisation.Aggregator,
                    ConsentExpiresAt = endsAt
                };

                await OpenBankingService.MoveTestConsentEndAsync(connection.ConnectionId, change,
                    ComponentCancellation);
            }
        }
        catch (Exception) when (!ComponentCancellation.IsCancellationRequested)
        {
            Snackbar.Add("Couldn't move the access end, try again", Severity.Error);
        }
        finally
        {
            ApplicationState.HideLoading();
        }

        await LoadAsync();
    }

    /// <summary>
    /// Puts a connection's real end dates back, then forgets them.
    /// </summary>
    /// <param name="connection">The connection.</param>
    private async Task PutBackAsync(BankConnectionSummary connection)
    {
        if (!_kept.TryGetValue(connection.ConnectionId, out List<MoveTestConsentEnd>? real))
        {
            return;
        }

        ApplicationState.ShowLoading("Putting the access end back");

        try
        {
            foreach (MoveTestConsentEnd change in real)
            {
                await OpenBankingService.MoveTestConsentEndAsync(connection.ConnectionId, change,
                    ComponentCancellation);
            }

            await JsRuntime.InvokeVoidAsync("localStorage.removeItem", ComponentCancellation,
                StorageKeyOf(connection));
        }
        catch (Exception) when (!ComponentCancellation.IsCancellationRequested)
        {
            Snackbar.Add("Couldn't put the access end back, try again", Severity.Error);
        }
        finally
        {
            ApplicationState.HideLoading();
        }

        await LoadAsync();
    }

    /// <summary>
    /// A connection's access now, and whether its real end dates are kept.
    /// </summary>
    /// <param name="connection">The connection.</param>
    private string StateText(BankConnectionSummary connection)
    {
        string date = DateTime.SpecifyKind(connection.ConsentExpiresAt, DateTimeKind.Utc).ToLocalTime()
            .ToString("d MMM yyyy", CultureInfo.CurrentCulture);

        string state = connection.ConsentState switch
        {
            ConsentState.Lapsed => $"Access ended {date}",
            ConsentState.RenewSoon => $"Access ends {date}",
            _ => $"Access until {date}"
        };

        if (_kept.ContainsKey(connection.ConnectionId))
        {
            return $"{state}, real dates kept";
        }

        return state;
    }

    /// <summary>
    /// What a connection's kept end dates are stored under.
    /// </summary>
    /// <param name="connection">The connection.</param>
    private static string StorageKeyOf(BankConnectionSummary connection) =>
        $"{StorageKeyPrefix}{connection.ConnectionId:N}";

    /// <summary>
    /// End dates as stored, each aggregator and its end in round trip form, separated by semicolons.
    /// </summary>
    /// <param name="ends">The end dates.</param>
    private static string Format(List<MoveTestConsentEnd> ends) =>
        string.Join(';', ends.Select(static x =>
            $"{x.Aggregator}={x.ConsentExpiresAt.ToString("O", CultureInfo.InvariantCulture)}"));

    /// <summary>
    /// End dates as <see cref="Format"/> stored them.
    /// </summary>
    /// <param name="stored">What was stored.</param>
    private static List<MoveTestConsentEnd> Parse(string stored) =>
        stored.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(static x => x.Split('=', 2))
            .Select(static x => new MoveTestConsentEnd
            {
                Aggregator = Enum.Parse<OpenBankingAggregator>(x[0]),
                ConsentExpiresAt = DateTime.Parse(x[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            })
            .ToList();
}
