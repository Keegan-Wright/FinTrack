using FinanceTracker.Client.Common;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Client.Components.Debug;

/// <summary>
/// The overlay, banners and error bar the layout shows, brought up on the Debug page.
/// </summary>
public sealed partial class LayoutChecksSection
{
    /// <summary>
    /// How long the loading overlay stays.
    /// </summary>
    private const int OverlaySeconds = 5;

    /// <summary>
    /// How many connections the renew banner says need renewing, more than one to see the plural.
    /// </summary>
    private const int TestConnectionsToRenew = 2;

    /// <summary>
    /// The real count of connections to renew while the test one shows, null when it doesn't.
    /// </summary>
    private int? _connectionsToRenewBefore;

    /// <summary>
    /// Writes the critical error that brings up Blazor's error bar.
    /// </summary>
    [Inject]
    private ILogger<LayoutChecksSection> Logger { get; set; } = null!;

    /// <summary>
    /// Covers the page with the loading overlay for a few seconds.
    /// </summary>
    private async Task ShowOverlayAsync()
    {
        ApplicationState.ShowLoading("Checking the overlay");

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(OverlaySeconds), ComponentCancellation);
        }
        catch (OperationCanceledException)
        {
            // Left the page, the overlay goes all the same
        }
        finally
        {
            ApplicationState.HideLoading();
        }
    }

    /// <summary>
    /// Shows the update banner, as though the server had been updated.
    /// </summary>
    private void ShowUpdateBanner() => AppUpdate.ServerRuns($"{AppVersion.Full}-debug");

    /// <summary>
    /// Shows the renew banner, keeping the real count to put back.
    /// </summary>
    private void ShowRenewBanner()
    {
        _connectionsToRenewBefore = ApplicationState.ConnectionsToRenew;
        ApplicationState.ConnectionsToRenew = TestConnectionsToRenew;
    }

    /// <summary>
    /// Puts the real count of connections to renew back.
    /// </summary>
    private void PutRenewBannerBack()
    {
        ApplicationState.ConnectionsToRenew = _connectionsToRenewBefore ?? 0;
        _connectionsToRenewBefore = null;
    }

    /// <summary>
    /// Brings up Blazor's error bar. In the browser a critical log does, wiring its reload and dismiss buttons as a
    /// real error would.
    /// </summary>
    private void ShowErrorBar() => LogErrorBarCheck(Logger);

    /// <summary>
    /// The critical log that brings up the error bar.
    /// </summary>
    /// <param name="logger">Where it's written.</param>
    [LoggerMessage(Level = LogLevel.Critical, Message = "Showing the error bar from the Debug page")]
    private static partial void LogErrorBarCheck(ILogger logger);
}
