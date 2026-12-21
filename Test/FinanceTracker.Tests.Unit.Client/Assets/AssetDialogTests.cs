using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.Assets;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Assets;

public class AssetDialogTests : ComponentTestBase
{
    private static readonly DateOnly Today = new(2026, 11, 2);

    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    public AssetDialogTests()
    {
        Services.AddScoped<IValidator<NewAsset>, NewAssetValidator>();
        Services.AddScoped<IValidator<SaveAsset>, SaveAssetValidator>();
    }

    [Test]
    public async Task Save_NewAsset_ReturnsWhatWasEnteredValuedToday()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Workplace pension");
        await ChooseAsync("What it is", "Pension");
        Field("Value").Input("40000");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        NewAsset saved = (NewAsset)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(saved.Name).IsEqualTo("Workplace pension");
            await Assert.That(saved.Kind).IsEqualTo(AssetKind.Pension);
            await Assert.That(saved.Value).IsEqualTo(40_000m);
            await Assert.That(saved.ValuedOn).IsEqualTo(Today);
            await Assert.That(saved.RemindEveryMonths).IsEqualTo(3);
        }
    }

    [Test]
    public async Task Save_AddedEachMonth_ReturnsIt()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Workplace pension");
        Field("Value").Input("40000");
        Field("Added each month").Change("350");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((NewAsset)result!.Data!).AddedEachMonth).IsEqualTo(350m);
    }

    [Test]
    public async Task Save_ReminderTurnedOff_HasNone()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Car");
        await _dialogs.Find(".mud-switch input").ChangeAsync(new ChangeEventArgs { Value = false });

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((NewAsset)result!.Data!).RemindEveryMonths).IsNull();
    }

    [Test]
    public async Task Save_NoName_StaysOpenAndSaysSo()
    {
        // Arrange
        await OpenAsync(null);

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Name is required");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    [Test]
    public async Task Edit_StartsFromTheAssetAsItIs_AndHasNoValueToChange()
    {
        // Arrange
        Asset asset = AssetsPageTests.Asset("Car", 8_000m, AssetKind.Vehicle);
        await OpenAsync(asset);

        // Act
        bool hasValueField = _dialogs.FindAll(".mud-input-control label").Any(x => x.TextContent.Trim() == "Value");
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SaveAsset saved = (SaveAsset)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(hasValueField).IsFalse();
            await Assert.That(saved).IsNotTypeOf<NewAsset>();
            await Assert.That(saved.Name).IsEqualTo("Car");
            await Assert.That(saved.Kind).IsEqualTo(AssetKind.Vehicle);
            await Assert.That(saved.RemindEveryMonths).IsEqualTo(3);
        }
    }

    [Test]
    public async Task Save_InvestmentsMarkedAnIsa_IsAnIsa()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Stocks ISA");
        await ChooseAsync("What it is", "Investments");
        await IsaSwitch().ChangeAsync(new ChangeEventArgs { Value = true });

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((NewAsset)result!.Data!).IsIsa).IsTrue();
    }

    [Test]
    public async Task Save_MarkedAnIsaThenMadeAPension_IsntAnIsa()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Pension");
        await ChooseAsync("What it is", "Cash");
        await IsaSwitch().ChangeAsync(new ChangeEventArgs { Value = true });
        await ChooseAsync("What it is", "Pension");

        // Act
        bool offered = _dialogs.Markup.Contains("It's an ISA", StringComparison.Ordinal);
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(offered).IsFalse();
            await Assert.That(((NewAsset)result!.Data!).IsIsa).IsFalse();
        }
    }

    private async Task OpenAsync(Asset? asset)
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<AssetDialog> parameters = new()
        {
            { x => x.Asset, asset },
            { x => x.Today, Today }
        };
        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<AssetDialog>(null, parameters));
    }

    /// <summary>
    /// Opens the select labelled <paramref name="label"/> and clicks <paramref name="item"/>, as a user would.
    /// </summary>
    private async Task ChooseAsync(string label, string item)
    {
        await _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .MouseDownAsync(new MouseEventArgs());

        IElement option = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == item);

        await option.ClickAsync(new MouseEventArgs());
    }

    private IElement Field(string label) =>
        _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private IElement IsaSwitch() =>
        _dialogs.FindAll(".mud-switch").Single(x => x.TextContent.Contains("It's an ISA", StringComparison.Ordinal))
            .QuerySelector("input")!;

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
