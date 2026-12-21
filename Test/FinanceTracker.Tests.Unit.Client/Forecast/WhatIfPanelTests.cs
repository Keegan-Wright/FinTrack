using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.Forecast;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Forecast;

public class WhatIfPanelTests : ComponentTestBase
{
    private readonly IForecastService _forecastService = Substitute.For<IForecastService>();
    private readonly IForecastScenariosService _scenariosService = Substitute.For<IForecastScenariosService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly ApplicationState _applicationState = new();

    public WhatIfPanelTests()
    {
        Services.AddScoped<IValidator<ScenarioChange>, ScenarioChangeValidator>();
        Services.AddScoped<IValidator<SaveForecastScenario>, SaveForecastScenarioValidator>();
        Services.AddSingleton(_forecastService);
        Services.AddSingleton(_scenariosService);
        Services.AddSingleton(_savingsGoalsService);
        Services.AddSingleton(_debtsService);

        _scenariosService.GetScenariosAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<ForecastScenario>());

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());
        _forecastService.WhatIfAsync(Arg.Any<TryWhatIf>(), Arg.Any<CancellationToken>()).Returns(Result());
    }

    [Test]
    public async Task AddAChange_TriesItAndComparesWithNow()
    {
        // Arrange
        using CultureScope culture = new();

        (IRenderedComponent<WhatIfPanel> cut, IRenderedComponent<MudDialogProvider> dialogs,
            IRenderedComponent<MudPopoverProvider> popovers) = RenderPanel();

        // Act, cancel the rent
        await AddCancelRentAsync(cut, dialogs, popovers);

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Safe to spend a day"), TestTimeouts.Wait);

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Cancel Rent");
            await Assert.That(cut.Markup).Contains("£40.00");

            await _forecastService.Received(1).WhatIfAsync(Arg.Is<TryWhatIf>(x =>
                x.Changes.Single().Kind == ScenarioChangeKind.CancelBill &&
                x.Changes.Single().TargetId == Forecasts.RentId), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Save_New_AsksForANameAndSavesTheChanges()
    {
        // Arrange
        _scenariosService.AddScenarioAsync(Arg.Any<SaveForecastScenario>(), Arg.Any<CancellationToken>())
            .Returns(new ForecastScenario { Id = Guid.NewGuid(), Name = "No rent" });

        (IRenderedComponent<WhatIfPanel> cut, IRenderedComponent<MudDialogProvider> dialogs,
            IRenderedComponent<MudPopoverProvider> popovers) = RenderPanel();

        await AddCancelRentAsync(cut, dialogs, popovers);

        // Act
        Task saving = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Save")
            .ClickAsync(new MouseEventArgs());

        dialogs.WaitForElements(".mud-dialog input").Single().Input("No rent");

        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        await saving;

        // Assert
        await _scenariosService.Received(1).AddScenarioAsync(Arg.Is<SaveForecastScenario>(x =>
            x.Name == "No rent" && x.Changes.Count == 1), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Result_ChangeGone_SaysItChangesNothing()
    {
        // Arrange
        WhatIfResult gone = Result();
        gone.Gone[0] = true;
        _forecastService.WhatIfAsync(Arg.Any<TryWhatIf>(), Arg.Any<CancellationToken>()).Returns(gone);

        (IRenderedComponent<WhatIfPanel> cut, IRenderedComponent<MudDialogProvider> dialogs,
            IRenderedComponent<MudPopoverProvider> popovers) = RenderPanel();

        // Act
        await AddCancelRentAsync(cut, dialogs, popovers);

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("so it changes nothing"), TestTimeouts.Wait);
        await Assert.That(cut.FindAll(".ft-whatif__gone")).Count().IsEqualTo(1);
    }

    private static async Task AddCancelRentAsync(IRenderedComponent<WhatIfPanel> cut,
        IRenderedComponent<MudDialogProvider> dialogs, IRenderedComponent<MudPopoverProvider> popovers)
    {
        cut.WaitForState(() => cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Add a change"),
            TestTimeouts.Wait);

        Task adding = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Add a change")
            .ClickAsync(new MouseEventArgs());

        await dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(static x => x.QuerySelector("label")?.TextContent.Trim() == "Bill")
            .MouseDownAsync(new MouseEventArgs());

        IElement rent = popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(static x => x.TextContent.Trim() == "Rent");

        await rent.ClickAsync(new MouseEventArgs());

        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        await adding;
    }

    private (IRenderedComponent<WhatIfPanel>, IRenderedComponent<MudDialogProvider>,
        IRenderedComponent<MudPopoverProvider>) RenderPanel()
    {
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();

        IRenderedComponent<WhatIfPanel> cut = Render<WhatIfPanel>(p => p
            .Add(x => x.Forecast, Forecasts.Spring())
            .AddCascadingValue(_applicationState));

        return (cut, dialogs, popovers);
    }

    private static WhatIfResult Result() => new()
    {
        Before = new WhatIfSummary { SafeToSpendPerDay = 12.5m, LowestBeforePayday = 50m },
        After = new WhatIfSummary { SafeToSpendPerDay = 40m, LowestBeforePayday = 850m },
        Forecast = Forecasts.Spring(),
        Gone = [false]
    };
}
