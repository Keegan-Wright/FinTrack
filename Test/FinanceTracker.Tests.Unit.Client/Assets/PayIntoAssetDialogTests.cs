using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.Assets;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Unit.Client.Transactions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Assets;

public class PayIntoAssetDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    [Test]
    public async Task Choose_AnAsset_ReturnsIt()
    {
        // Arrange
        Asset pension = AssetsPageTests.Asset("Pension", 40_000m, AssetKind.Pension);
        await OpenAsync(TransactionListTests.Transaction("PENSION CO", -900m), [pension]);
        await ChooseAsync("Paid into", "Pension");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((PayIntoAsset)result!.Data!).AssetId).IsEqualTo(pension.Id);
    }

    [Test]
    public async Task Choose_NoAsset_ReturnsNone()
    {
        // Arrange
        Asset pension = AssetsPageTests.Asset("Pension", 40_000m, AssetKind.Pension);

        Transaction transaction = TransactionListTests.Transaction("PENSION CO", -900m,
            asset: new TransactionAsset { AssetId = pension.Id, AssetName = pension.Name });

        await OpenAsync(transaction, [pension]);
        await ChooseAsync("Paid into", "No asset");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((PayIntoAsset)result!.Data!).AssetId).IsNull();
    }

    [Test]
    [Arguments(-900, "Which asset did PENSION CO go into?", "It adds to that asset's value")]
    [Arguments(500, "Which asset did PENSION CO come out of?", "It takes value off that asset")]
    public async Task Render_SaysWhichWayTheMoneyWent(int amount, string title, string helper)
    {
        // Act
        await OpenAsync(TransactionListTests.Transaction("PENSION CO", amount), []);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains(title);
            await Assert.That(_dialogs.Markup).Contains(helper);
            await Assert.That(_dialogs.FindAll("a[href='Assets']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Choose_RunningCost_ReturnsItAsACost()
    {
        // Arrange
        Asset car = AssetsPageTests.Asset("Car", 8_000m, AssetKind.Vehicle);
        await OpenAsync(TransactionListTests.Transaction("FUEL CO", -60m), [car]);
        await ChooseKindAsync("Running cost");
        await ChooseAsync("Running cost of", "Car");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        PayIntoAsset chosen = (PayIntoAsset)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(chosen.AssetId).IsEqualTo(car.Id);
            await Assert.That(chosen.Kind).IsEqualTo(AssetLinkKind.Cost);
        }
    }

    [Test]
    public async Task Render_ACost_SaysItsValueStaysAsItIs()
    {
        // Arrange
        Asset car = AssetsPageTests.Asset("Car", 8_000m, AssetKind.Vehicle);

        Transaction transaction = TransactionListTests.Transaction("FUEL CO", -60m,
            asset: new TransactionAsset { AssetId = car.Id, AssetName = car.Name, Kind = AssetLinkKind.Cost });

        // Act
        await OpenAsync(transaction, [car]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Which asset is FUEL CO a running cost of?");
            await Assert.That(_dialogs.Markup).Contains("its value stays as it is");
        }
    }

    private async Task OpenAsync(Transaction transaction, List<Asset> assets)
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<PayIntoAssetDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.AssetChoices, assets }
        };

        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<PayIntoAssetDialog>(null, parameters));
    }

    /// <summary>
    /// Opens the select labelled <paramref name="label"/> and clicks <paramref name="item"/>, as a user would.
    /// </summary>
    private async Task ChooseAsync(string label, string item)
    {
        IElement select = _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label);

        await select.MouseDownAsync(new MouseEventArgs());

        IElement option = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == item);

        await option.ClickAsync(new MouseEventArgs());
    }

    private Task ChooseKindAsync(string kind) => _dialogs.InvokeAsync(() => _dialogs.FindAll(".mud-toggle-item")
        .Single(x => x.TextContent.Trim() == kind).Click());

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
