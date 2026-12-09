using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NetWorthPage = FinanceTracker.Client.Pages.NetWorth;

namespace FinanceTracker.Tests.Unit.Client.NetWorth;

public class NetWorthPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private static readonly DateOnly Today = new(2026, 11, 2);

    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();
    private readonly IAssetsService _assetsService = Substitute.For<IAssetsService>();
    private readonly ApplicationState _applicationState = new();

    public NetWorthPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_netWorthService);
        Services.AddSingleton(_assetsService);
        Services.AddScoped<IValidator<NewAsset>, NewAssetValidator>();
        Services.AddScoped<IValidator<SaveAsset>, SaveAssetValidator>();
        Services.AddScoped<IValidator<SetAssetValue>, SetAssetValueValidator>();
        Assets();
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
    }

    [Test]
    public async Task Render_ShowsTodaysFigureHowItsChangedAndWhatMakesItUp()
    {
        // Arrange
        using CultureScope culture = new();
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());

        // Act
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£1,460.00");
            await Assert.That(cut.Markup).Contains("Up £200.00 this month");
            await Assert.That(cut.Markup).Contains("No history from before this year");
            await Assert.That(cut.Markup).Contains("Car loan");
            await Assert.That(cut.Markup).Contains("is worked out from your transactions");
        }
    }

    [Test]
    public async Task Render_NoHistory_SaysItBuildsUpFromTheFirstSync()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthHistory());

        // Act
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("starts building up from your first sync");
    }

    [Test]
    public async Task Render_LoadsTheLastSixMonths()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());

        // Act
        RenderPage();

        // Assert
        await _netWorthService.Received(1).GetNetWorthAsync(new DateOnly(2026, 5, 2), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ChoosingAll_LoadsEverything()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Act
        await cut.FindAll("button").Single(x => x.TextContent.Trim() == "All").ClickAsync(new());

        // Assert
        await _netWorthService.Received(1).GetNetWorthAsync(null, Arg.Any<CancellationToken>());
    }

    private static NetWorthHistory History() => new()
    {
        Points =
        [
            new NetWorthPoint { Date = new DateOnly(2026, 10, 31), NetWorth = 1260m, IsDerived = true },
            new NetWorthPoint
            {
                Date = new DateOnly(2026, 11, 1), Assets = 2400m, Liabilities = 940m, NetWorth = 1460m
            }
        ],
        ChangeThisMonth = 200m,
        Breakdown =
        [
            new NetWorthItem { Name = "Current", Kind = NetWorthItemKind.Account, Amount = 2400m },
            new NetWorthItem { Name = "Car loan", Kind = NetWorthItemKind.Debt, Amount = -900m },
            new NetWorthItem { Name = "Card", Kind = NetWorthItemKind.Card, Amount = -40m }
        ]
    };

    [Test]
    public async Task Synced_RefreshesTheChosenRange()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());
        IRenderedComponent<NetWorthPage> cut = RenderPage();
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "1 year").ClickAsync(new());
        _netWorthService.ClearReceivedCalls();

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        await _netWorthService.Received(1).GetNetWorthAsync(new DateOnly(2025, 11, 2), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_Assets_ListsEachWithItsValueAndWhenItsDue()
    {
        // Arrange
        using CultureScope culture = new();
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());
        Assets(Asset("Home", 250_000m, isUpdateDue: true), Asset("Pension", 40_000m));

        // Act
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£250,000.00");
            await Assert.That(cut.Markup).Contains("Property · valued 2 Aug 2026");
            await Assert.That(cut.Markup).Contains("Due a new value");
            await Assert.That(cut.FindAll("a[href^='NetWorth/Assets/']")).Count().IsEqualTo(2);
            await Assert.That(cut.FindAll("[aria-label='Actions for Pension']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_NoAssets_SaysWhatToAdd()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());

        // Act
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("Add your home, a pension or investments");
    }

    [Test]
    public async Task AddAnAsset_AddsWhatWasEnteredAndCountsIt()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());
        _assetsService.AddAssetAsync(Arg.Any<NewAsset>(), Arg.Any<CancellationToken>())
            .Returns(Asset("Home", 250_000m));
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        IRenderedComponent<NetWorthPage> cut = RenderPage();
        Task adding = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Add an asset")
            .ClickAsync(new());
        Field(dialogs, "Name").Input("Home");
        Field(dialogs, "Value").Input("250000");
        _netWorthService.ClearReceivedCalls();

        // Act
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").ClickAsync(new());
        await adding.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await _assetsService.Received(1).AddAssetAsync(
                Arg.Is<NewAsset>(x => x.Name == "Home" && x.Kind == AssetKind.Property && x.Value == 250_000m &&
                                      x.ValuedOn == Today && x.RemindEveryMonths == 3),
                Arg.Any<CancellationToken>());
            await _netWorthService.Received(1).GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task UpdateValue_SavesItForToday()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());
        Asset home = Asset("Home", 250_000m);
        Assets(home);
        _assetsService.SetValueAsync(home.Id, Arg.Any<SetAssetValue>(), Arg.Any<CancellationToken>()).Returns(home);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<NetWorthPage> cut = RenderPage();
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
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());
        Asset car = Asset("Car", 8_000m, AssetKind.Vehicle);
        Assets(car);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<NetWorthPage> cut = RenderPage();
        Task deleting = await RowMenu.StartAsync(cut, popovers, "Car", "Delete");

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await deleting.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _assetsService.Received(1).DeleteAssetAsync(car.Id, Arg.Any<CancellationToken>());
    }

    internal static Asset Asset(string name, decimal value, AssetKind kind = AssetKind.Property,
        bool isUpdateDue = false) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Kind = kind,
        Value = value,
        ValuedOn = new DateOnly(2026, 8, 2),
        RemindEveryMonths = 3,
        UpdateDueOn = new DateOnly(2026, 11, 2),
        IsUpdateDue = isUpdateDue,
        Values = [new AssetValue { On = new DateOnly(2026, 8, 2), Value = value }]
    };

    private void Assets(params Asset[] assets) =>
        _assetsService.GetAssetsAsync(Arg.Any<CancellationToken>()).Returns(_ => assets.ToAsyncEnumerable());

    private static IElement Field(IRenderedComponent<MudDialogProvider> dialogs, string label) =>
        dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private IRenderedComponent<NetWorthPage> RenderPage()
    {
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return Render<NetWorthPage>(p => p.AddCascadingValue(_applicationState));
    }
}
