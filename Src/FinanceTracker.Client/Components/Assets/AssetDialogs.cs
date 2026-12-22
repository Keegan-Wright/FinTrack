using FinanceTracker.Contracts.Assets;
using MudBlazor;

namespace FinanceTracker.Client.Components.Assets;

/// <summary>
/// Opens the asset dialogs, for the net worth page and an asset's own page.
/// </summary>
public static class AssetDialogs
{
    /// <summary>
    /// Asks for a new asset, or changes to one.
    /// </summary>
    /// <param name="dialogService">Shows the dialog.</param>
    /// <param name="asset">The asset to change, null for a new one.</param>
    /// <param name="today">Today where the user is.</param>
    /// <returns>What the user entered, a <see cref="NewAsset"/> for a new one, null when they cancelled.</returns>
    public static async Task<SaveAsset?> AskForAssetAsync(IDialogService dialogService, Asset? asset, DateOnly today)
    {
        DialogParameters<AssetDialog> parameters = new()
        {
            { x => x.Asset, asset },
            { x => x.Today, today }
        };

        IDialogReference dialog = await dialogService.ShowAsync<AssetDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return null;
        }

        return (SaveAsset)result.Data!;
    }

    /// <summary>
    /// Asks what an asset is worth.
    /// </summary>
    /// <param name="dialogService">Shows the dialog.</param>
    /// <param name="asset">The asset.</param>
    /// <param name="today">Today where the user is.</param>
    /// <returns>The value the user entered, null when they cancelled.</returns>
    public static async Task<SetAssetValue?> AskForValueAsync(IDialogService dialogService, Asset asset,
        DateOnly today)
    {
        DialogParameters<AssetValueDialog> parameters = new()
        {
            { x => x.Asset, asset },
            { x => x.Today, today }
        };

        IDialogReference dialog = await dialogService.ShowAsync<AssetValueDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return null;
        }

        return (SetAssetValue)result.Data!;
    }

    /// <summary>
    /// Asks the user to confirm deleting an asset.
    /// </summary>
    /// <param name="dialogService">Shows the dialog.</param>
    /// <param name="asset">The asset.</param>
    /// <returns>Whether they confirmed.</returns>
    public static async Task<bool> ConfirmDeleteAsync(IDialogService dialogService, Asset asset)
    {
        bool? confirmed = await dialogService.ShowMessageBoxAsync($"Delete {asset.Name}?",
            "Its history goes too, and your net worth no longer counts it on any day. If you sold it, give it a " +
            "value of 0 instead to keep its history.",
            yesText: "Delete", cancelText: "Cancel");

        return confirmed == true;
    }
}
