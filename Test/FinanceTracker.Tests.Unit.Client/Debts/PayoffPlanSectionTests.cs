using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.Debts;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Debts;

public class PayoffPlanSectionTests : ComponentTestBase
{
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly ApplicationState _applicationState = new();
    private readonly DebtPayoffItem _card = PayoffPlanTextTests.Item("Credit card");
    private readonly DebtPayoffItem _loan = PayoffPlanTextTests.Item("Car loan");

    public PayoffPlanSectionTests()
    {
        Services.AddSingleton(_debtsService);

        // The plan as asked for, the saved one avalanche with nothing extra
        _debtsService.GetPayoffPlanAsync(Arg.Any<DebtPayoffSettings?>(), Arg.Any<CancellationToken>())
            .Returns(x => PlanFor(x.Arg<DebtPayoffSettings?>() ?? new DebtPayoffSettings()));

        _debtsService.SavePayoffSettingsAsync(Arg.Any<DebtPayoffSettings>(), Arg.Any<CancellationToken>())
            .Returns(x => PlanFor(x.Arg<DebtPayoffSettings>()));
    }

    [Test]
    public async Task Render_Saved_ComparesEachWayAndListsTheOrder()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<PayoffPlanSection> cut = RenderSection();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Highest rate first · your choice");
            await Assert.That(cut.Markup).Contains("Smallest balance first");
            await Assert.That(cut.Markup).Contains("As you are");
            await Assert.That(cut.Markup).Contains("Debt free by Mar 2028");
            await Assert.That(cut.Markup).Contains("7 months sooner and £420.00 less interest");
            await Assert.That(cut.Markup).Contains("Paid off debts' payments go here first");
            await Assert.That(cut.Markup).DoesNotContain("haven't saved");
            await Assert.That(cut.Markup).DoesNotContain("Include mortgages");
            await Assert.That(SaveButton(cut).HasAttribute("disabled")).IsTrue();
        }
    }

    [Test]
    public async Task TryIt_WithAnExtra_ShowsItWithoutSaving()
    {
        // Arrange
        IRenderedComponent<PayoffPlanSection> cut = RenderSection();
        await EnterExtraAsync(cut, "100");

        // Act
        await Button(cut, "Try it").ClickAsync(new MouseEventArgs());

        // Assert
        using (Assert.Multiple())
        {
            await _debtsService.Received().GetPayoffPlanAsync(Arg.Is<DebtPayoffSettings?>(x => x!.Extra == 100m),
                Arg.Any<CancellationToken>());

            await _debtsService.DidNotReceive().SavePayoffSettingsAsync(Arg.Any<DebtPayoffSettings>(),
                Arg.Any<CancellationToken>());

            await Assert.That(cut.Markup).Contains("Showing a plan you haven't saved");
            await Assert.That(cut.Markup).Contains("The extra goes here first");
        }
    }

    [Test]
    public async Task Save_WithAnExtra_SavesItAsTheirPlan()
    {
        // Arrange
        IRenderedComponent<PayoffPlanSection> cut = RenderSection();
        await EnterExtraAsync(cut, "100");

        // Act
        await SaveButton(cut).ClickAsync(new MouseEventArgs());

        // Assert
        using (Assert.Multiple())
        {
            await _debtsService.Received().SavePayoffSettingsAsync(Arg.Is<DebtPayoffSettings>(x => x.Extra == 100m),
                Arg.Any<CancellationToken>());

            await Assert.That(cut.Markup).DoesNotContain("haven't saved");
            await Assert.That(SaveButton(cut).HasAttribute("disabled")).IsTrue();
        }
    }

    [Test]
    public async Task Render_OnlyMortgagesLeft_SaysToIncludeThem()
    {
        // Arrange
        _debtsService.GetPayoffPlanAsync(Arg.Any<DebtPayoffSettings?>(), Arg.Any<CancellationToken>())
            .Returns(PayoffPlanTextTests.Plan(PayoffStrategy.Avalanche, mortgagesLeftOut: 1));

        // Act
        IRenderedComponent<PayoffPlanSection> cut = RenderSection(Mortgage());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Turn on Include mortgages to plan them");
            await Assert.That(cut.Markup).Contains("Include mortgages");
            await Assert.That(cut.Markup).Contains("1 mortgage left out");
        }
    }

    [Test]
    public async Task Render_NewDebts_WorksThePlanOutAgain()
    {
        // Arrange
        IRenderedComponent<PayoffPlanSection> cut = RenderSection();

        // Act
        cut.Render(p => p.Add(x => x.Debts, [DebtTextTests.Debt()]));

        // Assert
        await _debtsService.Received(2).GetPayoffPlanAsync(Arg.Any<DebtPayoffSettings?>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_WhenItFails_SaysSo()
    {
        // Arrange
        _debtsService.GetPayoffPlanAsync(Arg.Any<DebtPayoffSettings?>(), Arg.Any<CancellationToken>())
            .Returns<DebtPayoffPlan>(_ => throw new HttpRequestException("The server didn't answer"));

        // Act
        IRenderedComponent<PayoffPlanSection> cut = RenderSection();

        // Assert
        await Assert.That(cut.Markup).Contains("Couldn't work out a plan just now");
    }

    private DebtPayoffPlan PlanFor(DebtPayoffSettings settings) =>
        PayoffPlanTextTests.Plan(settings.Strategy, settings.Extra, 0, _card, _loan);

    private static Debt Mortgage() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Home",
        StartingBalance = 150_000m,
        StartedOn = new DateOnly(2020, 1, 1),
        InterestRate = 4m,
        MonthlyPayment = 900m,
        IsMortgage = true,
        Owed = 120_000m,
        Forecast = DebtTextTests.Paying(200, new DateOnly(2043, 5, 1))
    };

    private static async Task EnterExtraAsync(IRenderedComponent<PayoffPlanSection> cut, string extra) =>
        await cut.FindAll("input").First(static x => x.GetAttribute("inputmode") == "decimal")
            .ChangeAsync(new ChangeEventArgs { Value = extra });

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<PayoffPlanSection> cut, string text) =>
        cut.FindAll("button").Single(x => x.TextContent.Contains(text));

    private static AngleSharp.Dom.IElement SaveButton(IRenderedComponent<PayoffPlanSection> cut) =>
        Button(cut, "Save as your plan");

    private IRenderedComponent<PayoffPlanSection> RenderSection(params Debt[] debts)
    {
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return Render<PayoffPlanSection>(p => p
            .Add(x => x.Debts, debts.Length == 0 ? [DebtTextTests.Debt()] : debts)
            .AddCascadingValue(_applicationState));
    }
}
