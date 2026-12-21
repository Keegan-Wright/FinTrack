using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Notifications;

public class ForecastNoticesTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Now = new(2026, 12, 4, 9, 30, 0, DateTimeKind.Utc);
    private static readonly DateOnly Payday = new(2026, 12, 31);

    private readonly INotifier _notifier = Substitute.For<INotifier>();
    private readonly IForecastService _forecastService = Substitute.For<IForecastService>();

    [Before(Test)]
    public async Task SetUpAsync() => await Scenario.Do(s => s.UserScenario.WithUser(Username));

    [Test]
    public async Task Notify_GoesBelowZero_SaysWhenAndHowLow()
    {
        // Arrange
        using CultureScope culture = new();
        Returns(Below());

        // Act
        await NotifyAsync(Now);

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.ForecastBelowZero,
            "forecast-below-zero:20261204093000", "Forecast to go below £0.00 on 21 December",
            "Your money is forecast to run short before payday",
            "Your spending accounts are forecast to be at -£150.00 on 23 December, before payday on 31 December.",
            ForecastNotices.ForecastLink, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_NoPay_SaysBeforeTheEndOfTheMonth()
    {
        // Arrange
        using CultureScope culture = new();
        CashFlowForecast forecast = Below();

        Returns(new CashFlowForecast
        {
            FirstBelowZeroOn = forecast.FirstBelowZeroOn, GoesBelowZero = true,
            LowestSpendableBalance = forecast.LowestSpendableBalance, LowestSpendableOn = forecast.LowestSpendableOn
        });

        // Act
        await NotifyAsync(Now);

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.ForecastBelowZero, Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(),
            "Your spending accounts are forecast to be at -£150.00 on 23 December, before the end of the month.",
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_StillBelowAtTheNextSync_SaysItOnce()
    {
        // Arrange
        Returns(Below());

        // Act
        await NotifyAsync(Now);
        await NotifyAsync(Now.AddHours(4));

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.ForecastBelowZero, Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_BackAboveThenBelowAgain_SaysItAgain()
    {
        // Arrange
        Returns(Below());
        await NotifyAsync(Now);
        Returns(new CashFlowForecast());
        await NotifyAsync(Now.AddHours(4));
        Returns(Below());

        // Act
        await NotifyAsync(Now.AddHours(8));

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.ForecastBelowZero,
            "forecast-below-zero:20261204173000", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_NeverBelow_SaysNothingAndSavesNothing()
    {
        // Arrange
        Returns(new CashFlowForecast());

        // Act
        await NotifyAsync(Now);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await _notifier.DidNotReceive().NotifyWithAmountsAsync(Arg.Any<NotificationKind>(), Arg.Any<string>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>());

            await Assert.That(await context.ForecastSettings.AnyAsync(CancellationToken)).IsFalse();
        }
    }

    /// <summary>
    /// A forecast going below nothing on 21 December, lowest at -£150 on the 23rd, before payday on the 31st.
    /// </summary>
    private static CashFlowForecast Below() => new()
    {
        NextPayday = Payday,
        SpendUntil = Payday.AddDays(-1),
        FirstBelowZeroOn = new DateOnly(2026, 12, 21),
        LowestSpendableBalance = -150m,
        LowestSpendableOn = new DateOnly(2026, 12, 23),
        GoesBelowZero = true
    };

    private void Returns(CashFlowForecast forecast) =>
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(forecast);

    private Task NotifyAsync(DateTime now) =>
        new ForecastNotices(CurrentUserFor(Username), DbContextFactory, NullLogger<ForecastNotices>.Instance,
            _forecastService, _notifier, new FixedTimeProvider(now, TimeZoneInfo.Utc)).NotifyAsync(CancellationToken);
}
