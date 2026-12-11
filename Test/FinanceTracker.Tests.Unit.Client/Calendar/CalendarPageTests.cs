using Bunit;
using CalendarPage = FinanceTracker.Client.Pages.Calendar;
using FinanceTracker.Client.Common;
using FinanceTracker.Client;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Calendar;

public class CalendarPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 3, 14, 12, 0, 0, DateTimeKind.Utc);

    private readonly ICalendarService _calendarService = Substitute.For<ICalendarService>();
    private readonly IForecastService _forecastService = Substitute.For<IForecastService>();
    private readonly ApplicationState _applicationState = new();

    public CalendarPageTests()
    {
        AddBunitPersistentComponentState();
        ISavingsGoalsService savingsGoalsService = Substitute.For<ISavingsGoalsService>();
        savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SavingsGoal>());

        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(new CashFlowForecast());

        Services.AddSingleton(_calendarService);
        Services.AddSingleton(_forecastService);
        Services.AddSingleton(savingsGoalsService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
    }

    [Test]
    public async Task Render_TodayWithAnEventAndADebt_ListsThemInTheDayPanel()
    {
        // Arrange
        using CultureScope culture = new();
        Month(new CalendarItems
        {
            Date = new DateTime(2026, 3, 14),
            Events = [CalendarTextTests.Event(target: 100m, goalName: "Gifts", saved: 40m, notes: "Book a table")],
            Debts =
            [
                new CalendarDebtItem { DebtId = Guid.NewGuid(), Name = "Car loan", Kind = CalendarDebtDate.PaidOff }
            ]
        });

        // Act
        IRenderedComponent<CalendarPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Birthday");
            await Assert.That(cut.Markup).Contains("£40.00 of £100.00 saved in Gifts");
            await Assert.That(cut.Markup).Contains("Book a table");
            await Assert.That(cut.Markup).Contains("Car loan");
            await Assert.That(cut.Markup).Contains("Forecast to be paid off");
            await Assert.That(cut.FindAll("a[href^='Debts/']")).Count().IsEqualTo(1);
            await Assert.That(cut.FindAll("[aria-label='Actions for Birthday']")).Count().IsEqualTo(1);
            await Assert.That(cut.FindAll("[aria-label='1 event']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_AWarrantyEnding_MarksTheDayWithAShieldAndLinksToTheTransaction()
    {
        // Arrange
        using CultureScope culture = new();
        Month(new CalendarItems
        {
            Date = new DateTime(2026, 3, 14),
            PurchaseDates =
            [
                new CalendarPurchaseItem
                {
                    TransactionId = Guid.NewGuid(), Description = "ELECTRICALS", Paid = 49.99m,
                    BoughtOn = new DateOnly(2025, 3, 14), Kind = CalendarPurchaseDate.WarrantyEnds
                }
            ]
        });

        // Act
        IRenderedComponent<CalendarPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("[aria-label='A warranty ends']")).Count().IsEqualTo(1);
            await Assert.That(cut.FindAll("[aria-label='The last day to return something']")).IsEmpty();
            await Assert.That(cut.Markup).Contains("Warranty ends, bought 14 March 2025");
            await Assert.That(cut.FindAll("a[href^='Transactions#']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_QuietDay_StillOffersAnEvent()
    {
        // Arrange
        Month();

        // Act
        IRenderedComponent<CalendarPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("A quiet day");
            await Assert.That(cut.FindAll("button").Count(x => x.TextContent.Trim() == "Add event")).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Synced_RefreshesTheMonthShown()
    {
        // Arrange
        using CultureScope culture = new();
        Month();
        List<CalendarItems> april = [];
        _calendarService.GetMonthItemsAsync(4, 2026, Arg.Any<CancellationToken>())
            .Returns(_ => april.ToAsyncEnumerable());
        IRenderedComponent<CalendarPage> cut = RenderPage();
        await cut.InvokeAsync(() => cut.Find("button[aria-label='Next month']").Click());
        cut.WaitForState(() => cut.FindAll("[role='grid'][aria-label='April 2026']").Count == 1);
        april.Add(new CalendarItems
        {
            Date = new DateTime(2026, 4, 1),
            Events = [CalendarTextTests.Event(target: 100m, goalName: "Gifts", saved: 40m, notes: null)]
        });

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("[role='grid'][aria-label='April 2026']")).Count().IsEqualTo(1);
            await Assert.That(cut.Markup).Contains("Birthday");
            _calendarService.Received(1).GetMonthItemsAsync(3, 2026, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_Forecast_ShowsTheBalanceUnderDaysAheadOnly()
    {
        // Arrange, today the 14th and the two days after, the 16th below nothing
        using CultureScope culture = new();
        Month();
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(new CashFlowForecast
        {
            Days =
            [
                ForecastDay(14, 900m),
                ForecastDay(15, 812.5m),
                ForecastDay(16, -20m)
            ]
        });

        // Act
        IRenderedComponent<CalendarPage> cut = RenderPage();

        // Assert
        List<string> shown = [.. cut.FindAll(".ft-calendar__forecast").Select(static x => x.TextContent.Trim())];
        using (Assert.Multiple())
        {
            await Assert.That(shown).IsEquivalentTo(["£812.50", "-£20.00"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(cut.FindAll(".ft-calendar__forecast.ft-money--out")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task SelectDayAhead_SaysItsForecastBalance()
    {
        // Arrange
        using CultureScope culture = new();
        Month();
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(new CashFlowForecast
        {
            Days = [ForecastDay(14, 900m), ForecastDay(15, 812.5m)]
        });
        IRenderedComponent<CalendarPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() =>
            cut.FindAll("button.ft-calendar__day").Single(x => x.QuerySelector(".ft-calendar__forecast") is not null)
                .Click());

        // Assert
        await Assert.That(cut.Markup).Contains("Forecast balance £812.50, savings left out");
    }

    /// <summary>
    /// A day of March 2026's forecast, its balance for every account but savings.
    /// </summary>
    private static ForecastDay ForecastDay(int day, decimal spendableBalance) => new()
    {
        Date = new DateOnly(2026, 3, day), Balance = spendableBalance, SpendableBalance = spendableBalance
    };

    /// <summary>
    /// March 2026, with <paramref name="days"/> in place of the empty days they're on.
    /// </summary>
    private void Month(params CalendarItems[] days)
    {
        List<CalendarItems> month = Enumerable.Range(1, 31)
            .Select(day => days.FirstOrDefault(x => x.Date.Day == day) ??
                           new CalendarItems { Date = new DateTime(2026, 3, day) })
            .ToList();
        _calendarService.GetMonthItemsAsync(3, 2026, Arg.Any<CancellationToken>())
            .Returns(_ => month.ToAsyncEnumerable());
    }

    private IRenderedComponent<CalendarPage> RenderPage() =>
        Render<CalendarPage>(p => p.AddCascadingValue(_applicationState));
}
