using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Renewals;
using MudBlazor;

namespace FinanceTracker.Client.Components.Renewals;

/// <summary>
/// Opens the renewal dialogs, for the renewals page, a renewal's own page and an asset's page.
/// </summary>
public static class RenewalDialogs
{
    /// <summary>
    /// Asks for a new renewal, or changes to one.
    /// </summary>
    /// <param name="dialogService">Shows the dialog.</param>
    /// <param name="renewal">The renewal to change, null for a new one.</param>
    /// <param name="bills">The bills it can be linked to.</param>
    /// <param name="assets">The assets it can be linked to.</param>
    /// <param name="forAssetId">The asset a new one is for, null for none.</param>
    /// <returns>What the user entered, null when they cancelled.</returns>
    public static async Task<SaveRenewal?> AskForRenewalAsync(IDialogService dialogService, Renewal? renewal,
        IReadOnlyList<Bill> bills, IReadOnlyList<Asset> assets, Guid? forAssetId = null)
    {
        DialogParameters<RenewalDialog> parameters = new()
        {
            { x => x.Renewal, renewal },
            { x => x.BillChoices, bills },
            { x => x.AssetChoices, assets },
            { x => x.ForAssetId, forAssetId }
        };

        IDialogReference dialog = await dialogService.ShowAsync<RenewalDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return null;
        }

        return (SaveRenewal)result.Data!;
    }

    /// <summary>
    /// Asks when a renewal was renewed.
    /// </summary>
    /// <param name="dialogService">Shows the dialog.</param>
    /// <param name="renewal">The renewal.</param>
    /// <param name="today">Today where the user is.</param>
    /// <returns>The day the user entered, null when they cancelled.</returns>
    public static async Task<RenewRenewal?> AskForRenewedAsync(IDialogService dialogService, Renewal renewal,
        DateOnly today)
    {
        DialogParameters<RenewDialog> parameters = new()
        {
            { x => x.Renewal, renewal },
            { x => x.Today, today }
        };

        IDialogReference dialog = await dialogService.ShowAsync<RenewDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return null;
        }

        return (RenewRenewal)result.Data!;
    }

    /// <summary>
    /// Asks the user to confirm deleting a renewal.
    /// </summary>
    /// <param name="dialogService">Shows the dialog.</param>
    /// <param name="renewal">The renewal.</param>
    /// <returns>Whether they confirmed.</returns>
    public static async Task<bool> ConfirmDeleteAsync(IDialogService dialogService, Renewal renewal)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        bool? confirmed = await dialogService.ShowMessageBoxAsync($"Delete {renewal.Name}?",
            "Its history and the documents kept with it go too, and you're no longer reminded of it.",
            yesText: "Delete", cancelText: "Cancel");

        return confirmed == true;
    }
}
