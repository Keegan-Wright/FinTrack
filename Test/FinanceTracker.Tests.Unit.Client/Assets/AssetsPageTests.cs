using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using AssetsPage = FinanceTracker.Client.Pages.Assets;

namespace FinanceTracker.Tests.Unit.Client.Assets;

public class AssetsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 11, 2);

    private readonly IAssetsService _assetsService = Substitute.For<IAssetsService>();
    private readonly ApplicationState _applicationState = new();

    public AssetsPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_assetsService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        Services.AddScoped<IValidator<NewAsset>, NewAssetValidator>();
        Services.AddScoped<IValidator<SaveAsset>, SaveAssetValidator>();
        Services.AddScoped<IValidator<SetAssetValue>, SetAssetValueValidator>();
        Assets();
    }

    [Test]
    public async Task Render_Assets_ListsEachWithItsValueAndWhenItsDue()
    {
        // Arrange
        using CultureScope culture = new();
        Assets(Asset("Home", 250_000m, isUpdateDue: true), Asset("Pension", 40_000m));

        // Act
        IRenderedComponent<AssetsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£250,000.00");
            await Assert.That(cut.Markup).Contains("Property · valued 2 Aug 2026");
            await Assert.That(cut.Markup).Contains("Due a new value");
            await Assert.That(cut.Markup).Contains("Across 2 assets · 1 due a new value");
            await Assert.That(cut.FindAll("a[href^='Assets/']")).Count().IsEqualTo(2);
            await Assert.That(cut.FindAll("[aria-label='Actions for Pension']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_NoAssets_SaysWhatToAdd()
    {
        // Arrange

        // Act
        IRenderedComponent<AssetsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("Add your home, a pension or investments");
    }

    [Test]
    public async Task AddAnAsset_AddsWhatWasEntered()
    {
        // Arrange
        _assetsService.AddAssetAsync(Arg.Any<NewAsset>(), Arg.Any<CancellationToken>())
            .Returns(Asset("Home", 250_000m));
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        IRenderedComponent<AssetsPage> cut = RenderPage();
        Task adding = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Add an asset")
            .ClickAsync(new());
        Field(dialogs, "Name").Input("Home");
        Field(dialogs, "Value").Input("250000");

        // Act
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").ClickAsync(new());
        await adding.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _assetsService.Received(1).AddAssetAsync(
            Arg.Is<NewAsset>(x => x.Name == "Home" && x.Kind == AssetKind.Property && x.Value == 250_000m &&
                                  x.ValuedOn == Today && x.RemindEveryMonths == 3),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpdateValue_SavesItForToday()
    {
        // Arrange
        Asset home = Asset("Home", 250_000m);
        Assets(home);
        _assetsService.SetValueAsync(home.Id, Arg.Any<SetAssetValue>(), Arg.Any<CancellationToken>()).Returns(home);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<AssetsPage> cut = RenderPage();
        Task updating = await RowMenu.StartAsync(cut, popovers, "Home", "Update value");
        Field(dialogs, "Value").Input("262500");

        // Act
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").ClickAsync(new());
        await updating.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _assetsService.Received(1).SetValueAsync(home.Id,
            Arg.Is<SetAssetValue>(x => x.Value == 262_500m && x.On == Today), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Delete_Confirmed_DeletesIt()
    {
        // Arrange
        Asset car = Asset("Car", 8_000m, AssetKind.Vehicle);
        Assets(car);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<AssetsPage> cut = RenderPage();
        Task deleting = await RowMenu.StartAsync(cut, popovers, "Car", "Delete");

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await deleting.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _assetsService.Received(1).DeleteAssetAsync(car.Id, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_SharedWithThem_SaysWhoseAndOnlyItsOwnerDeletesIt()
    {
        // Arrange
        Assets(Asset("Home", 250_000m, sharedBy: "Jane Doe"), Asset("Car", 8_000m, sharedBy: "Jane Doe",
            canChange: false));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<AssetsPage> cut = RenderPage();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Home");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Jane Doe's · you can change it");
            await Assert.That(cut.Markup).Contains("Jane Doe's · you can see it");
            await Assert.That(cut.FindAll("[aria-label='Actions for Car']")).IsEmpty();
            await Assert.That(items.Select(static x => x.Text)).IsEquivalentTo(["Update value", "Edit"]);
        }
    }

    internal static Asset Asset(string name, decimal value, AssetKind kind = AssetKind.Property,
        bool isUpdateDue = false, string? sharedBy = null, bool canChange = true) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Kind = kind,
        Value = value,
        ValuedOn = new DateOnly(2026, 8, 2),
        RemindEveryMonths = 3,
        UpdateDueOn = new DateOnly(2026, 11, 2),
        IsUpdateDue = isUpdateDue,
        SharedBy = sharedBy,
        CanChange = canChange,
        Values = [new AssetValue { On = new DateOnly(2026, 8, 2), Value = value }]
    };

    private void Assets(params Asset[] assets) =>
        _assetsService.GetAssetsAsync(Arg.Any<CancellationToken>()).Returns(_ => assets.ToAsyncEnumerable());

    private static IElement Field(IRenderedComponent<MudDialogProvider> dialogs, string label) =>
        dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private IRenderedComponent<AssetsPage> RenderPage()
    {
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return Render<AssetsPage>(p => p.AddCascadingValue(_applicationState));
    }
}
