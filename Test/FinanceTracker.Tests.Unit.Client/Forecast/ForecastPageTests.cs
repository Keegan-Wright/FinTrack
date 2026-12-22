using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using ForecastPage = FinanceTracker.Client.Pages.Planning.Forecast;

namespace FinanceTracker.Tests.Unit.Client.Forecast;

public class ForecastPageTests : ComponentTestBase
{
    private readonly IForecastService _forecastService = Substitute.For<IForecastService>();
    private readonly IForecastScenariosService _scenariosService = Substitute.For<IForecastScenariosService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly ApplicationState _applicationState = new();

    public ForecastPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddScoped<IValidator<ChangeKeepAtLeast>, ChangeKeepAtLeastValidator>();
        Services.AddSingleton(_forecastService);
        Services.AddSingleton(_scenariosService);
        Services.AddSingleton(_savingsGoalsService);
        Services.AddSingleton(_debtsService);

        _scenariosService.GetScenariosAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<ForecastScenario>());

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<FinanceTracker.Contracts.SavingsGoals.SavingsGoal>());

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<FinanceTracker.Contracts.Debts.Debt>());

        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(Forecasts.Spring());
    }

    [Test]
    public async Task Render_ShowsSafeToSpendTheLowestAndTheDaysUpToPayday()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<ForecastPage> cut = RenderPage();

        // Assert, pay on the 18th is after safe to spend's last day
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£12.50");
            await Assert.That(cut.Markup).Contains("A day until payday on Wed 18 Mar");
            await Assert.That(cut.Markup).Contains("On Mon 16 Mar, savings left out");

            await Assert.That(DayHeadings(cut)).IsEquivalentTo(["Sun 15 Mar", "Mon 16 Mar"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(cut.Markup).DoesNotContain("below £0.00");
        }
    }

    [Test]
    public async Task ShowThreeMonths_ListsEveryDayWithMoneyInOrOut()
    {
        // Arrange
        using CultureScope culture = new();
        IRenderedComponent<ForecastPage> cut = RenderPage();

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Show 3 months")
            .ClickAsync(new MouseEventArgs());

        // Assert
        await Assert.That(DayHeadings(cut)).IsEquivalentTo(["Sun 15 Mar", "Mon 16 Mar", "Wed 18 Mar"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Render_GoesBelowZero_WarnsWhen()
    {
        // Arrange
        using CultureScope culture = new();
        CashFlowForecast forecast = Forecasts.Spring();

        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(new CashFlowForecast
        {
            Accounts = forecast.Accounts, Days = forecast.Days, NextPayday = forecast.NextPayday,
            SpendUntil = forecast.SpendUntil, FirstBelowZeroOn = new DateOnly(2026, 3, 16), GoesBelowZero = true
        });

        // Act
        IRenderedComponent<ForecastPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Find(".mud-alert").TextContent)
            .Contains("Your spending accounts are forecast to go below £0.00 on Mon 16 Mar, " +
                      "before payday on Wed 18 Mar.");
    }

    [Test]
    public async Task Render_NoAccounts_SaysToConnectOne()
    {
        // Arrange
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(new CashFlowForecast());

        // Act
        IRenderedComponent<ForecastPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("Connect a bank account on the Accounts page to see your forecast.");
    }

    [Test]
    public async Task ChangeKeepAtLeast_SavesTheAmount()
    {
        // Arrange
        using CultureScope culture = new();

        _forecastService.ChangeKeepAtLeastAsync(Arg.Any<ChangeKeepAtLeast>(), Arg.Any<CancellationToken>())
            .Returns(Forecasts.Spring());

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<ForecastPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Change")
            .Click());

        dialogs.WaitForElements(".mud-dialog input").Single().Input("150");

        // Found and pressed in one go, as the dialog renders again after the input
        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .Click());

        cut.WaitForState(() => _forecastService.ReceivedCalls()
            .Any(static x => x.GetMethodInfo().Name == nameof(IForecastService.ChangeKeepAtLeastAsync)));

        // Assert
        await _forecastService.Received(1).ChangeKeepAtLeastAsync(Arg.Is<ChangeKeepAtLeast>(x => x.Amount == 150m),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_OffersAWhatIf()
    {
        // Act
        IRenderedComponent<ForecastPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Add a change to see what it does to your forecast"),
            TestTimeouts.Wait);

        await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Add a change")).IsTrue();
    }

    [Test]
    public async Task Synced_LoadsTheForecastAgain()
    {
        // Arrange
        IRenderedComponent<ForecastPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        await _forecastService.Received(2).GetForecastAsync(Arg.Any<CancellationToken>());
    }

    private static List<string> DayHeadings(IRenderedComponent<ForecastPage> cut) =>
        [.. cut.FindAll(".ft-forecast__day-head h3").Select(static (IElement x) => x.TextContent.Trim())];

    private IRenderedComponent<ForecastPage> RenderPage() =>
        Render<ForecastPage>(p => p.AddCascadingValue(_applicationState));
}
