using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NetWorthPage = FinanceTracker.Client.Pages.NetWorth;

namespace FinanceTracker.Tests.Unit.Client.NetWorth;

public class NetWorthPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly ApplicationState _applicationState = new();

    public NetWorthPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_netWorthService);
        Services.AddSingleton(_exportsService);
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
    public async Task Render_AccountsInOtherCurrencies_ListsThemApartSayingWhy()
    {
        // Arrange
        using CultureScope culture = new("en-GB");
        NetWorthHistory history = History();
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(
            new NetWorthHistory
            {
                Points = history.Points,
                ChangeThisMonth = history.ChangeThisMonth,
                Breakdown = history.Breakdown,
                InOtherCurrencies =
                [
                    new NetWorthItem
                    {
                        Name = "Euros", Kind = NetWorthItemKind.Account, Amount = 300m, Currency = "EUR"
                    }
                ]
            });

        // Act
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("In other currencies");
            await Assert.That(cut.Markup).Contains("Money in EUR isn't counted, as it isn't converted to GBP.");
            await Assert.That(cut.Markup).Contains("EUR 300.00");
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
    public async Task Render_WithHistory_LinksToTheAssetsPage()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());

        // Act
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.FindAll("a[href='Assets']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Render_LookingAhead_ShowsTheProjectionNotTheHistory()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());

        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthProjection { NeedsBornIn = true, TargetAge = 67 });

        // Act
        IRenderedComponent<NetWorthPage> cut = RenderPage("ahead");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("needs the month you were born");
            await Assert.That(cut.Markup).DoesNotContain("What makes it up");
            await Assert.That(cut.Markup).DoesNotContain("3 months");
        }
    }

    [Test]
    public async Task ExportPdf_OverTime_MakesTheNetWorthPdfForTheRange()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());
        IRenderedComponent<NetWorthPage> cut = RenderPage();

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Contains("Export PDF"))
            .ClickAsync(new MouseEventArgs());

        // Assert
        await _exportsService.Received(1).WriteNetWorthAsync(DateOnly.FromDateTime(Now).AddMonths(-6),
            Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ExportPdf_LookingAheadWithAWhatIf_MakesTheProjectionPdfWithIt()
    {
        // Arrange
        using CultureScope culture = new();
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(History());

        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(LookingAheadTests.Projection());

        IRenderedComponent<NetWorthPage> cut = RenderPage("ahead");

        await cut.FindAll("input").First(static x => x.GetAttribute("inputmode") == "numeric")
            .ChangeAsync(new ChangeEventArgs { Value = "2" });

        await cut.FindAll("button").Single(static x => x.TextContent.Contains("Try it"))
            .ClickAsync(new MouseEventArgs());

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Contains("Export PDF"))
            .ClickAsync(new MouseEventArgs());

        // Assert
        await _exportsService.Received(1).WriteProjectionAsync(Arg.Is<ProjectionWhatIf>(static x => x.YearsLater == 2),
            Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    private IRenderedComponent<NetWorthPage> RenderPage(string? tab = null)
    {
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return Render<NetWorthPage>(p => p.AddCascadingValue(_applicationState).Add(x => x.TabSlug, tab));
    }
}
