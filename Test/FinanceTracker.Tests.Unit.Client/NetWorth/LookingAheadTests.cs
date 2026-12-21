using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.NetWorth;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.NetWorth;

public class LookingAheadTests : ComponentTestBase
{
    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly ApplicationState _applicationState = new();

    public LookingAheadTests()
    {
        Services.AddSingleton(_netWorthService);
        Services.AddSingleton(_exportsService);
    }

    [Test]
    public async Task Render_NotSaidWhenBorn_AsksToSetItUp()
    {
        // Arrange
        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthProjection { NeedsBornIn = true, TargetAge = 67 });

        // Act
        IRenderedComponent<LookingAhead> cut = RenderPanel();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("needs the month you were born");
            await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Contains("Set it up"))).IsTrue();
        }
    }

    [Test]
    public async Task Render_PastTheTargetAge_AsksForALaterOne()
    {
        // Arrange
        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthProjection { IsPastTargetAge = true, TargetAge = 40 });

        // Act
        IRenderedComponent<LookingAhead> cut = RenderPanel();

        // Assert
        await Assert.That(cut.Markup).Contains("already 40 or older");
    }

    [Test]
    public async Task Render_Projected_ShowsTheEndTheFigureWithoutTheHomeAndWhatsPaidOff()
    {
        // Arrange
        using CultureScope culture = new();

        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(Projection());

        // Act
        IRenderedComponent<LookingAhead> cut = RenderPanel();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("At 67");
            await Assert.That(cut.Markup).Contains("£400,000.00");
            await Assert.That(cut.Markup).Contains("Without your home");
            await Assert.That(cut.Markup).Contains("£150,000.00");
            await Assert.That(cut.Markup).Contains("Worked out from your last 12 months");
            await Assert.That(cut.Markup).Contains("Paid off Dec 2029, at 39");
        }
    }

    [Test]
    public async Task TryIt_WithAWhatIf_ShowsItWithoutSaving()
    {
        // Arrange
        using CultureScope culture = new();

        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(Projection());

        IRenderedComponent<LookingAhead> cut = RenderPanel();

        await cut.FindAll("input").First(static x => x.GetAttribute("inputmode") == "decimal")
            .ChangeAsync(new ChangeEventArgs { Value = "200" });

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Contains("Try it"))
            .ClickAsync(new MouseEventArgs());

        // Assert
        using (Assert.Multiple())
        {
            await _netWorthService.Received().GetProjectionAsync(
                Arg.Is<ProjectionWhatIf>(x => x.ExtraMonthlySaving == 200m), Arg.Any<CancellationToken>());

            await _netWorthService.DidNotReceive().SaveProjectionSettingsAsync(Arg.Any<ProjectionSettings>(),
                Arg.Any<CancellationToken>());

            await Assert.That(cut.Markup).Contains("Showing £200.00 more a month");
        }
    }

    [Test]
    public async Task ExportPdf_WithAWhatIfShown_MakesThePdfWithIt()
    {
        // Arrange
        using CultureScope culture = new();

        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(Projection());

        IRenderedComponent<LookingAhead> cut = RenderPanel();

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

    /// <summary>
    /// To 67 from 36, a home counted and a car loan paid off on the way.
    /// </summary>
    private static NetWorthProjection Projection() => new()
    {
        Settings = new ProjectionSettings { BornIn = new DateOnly(1990, 6, 1) },
        TargetAge = 67,
        MonthlySaving = 640m,
        WorkedOutSaving = 640m,
        WorkedOutMonths = 12,
        BandPoints = 2,
        HasHome = true,
        Points =
        [
            new ProjectionPoint { Age = 36, Low = 50_000m, Middle = 50_000m, High = 50_000m, WithoutHome = 5_000m },
            new ProjectionPoint
            {
                Age = 67, Low = 310_000m, Middle = 400_000m, High = 520_000m, WithoutHome = 150_000m
            }
        ],
        Payoffs = [new ProjectionPayoff { Name = "Car loan", On = new DateOnly(2029, 12, 1) }]
    };

    private IRenderedComponent<LookingAhead> RenderPanel()
    {
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return Render<LookingAhead>(p => p.AddCascadingValue(_applicationState));
    }
}
