using System.Text.Json;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class EventAndPayToolsTests : AiToolTestBase
{
    private readonly ICalendarService _calendarService = Substitute.For<ICalendarService>();
    private readonly IPayPeriodsService _payPeriodsService = Substitute.For<IPayPeriodsService>();
    private readonly IHouseholdMemberService _householdMemberService = Substitute.For<IHouseholdMemberService>();

    public EventAndPayToolsTests()
    {
        Services.AddSingleton(_calendarService);
        Services.AddSingleton(_payPeriodsService);
        Services.AddSingleton(_householdMemberService);
        _householdMemberService.GetHouseholdIncomeAsync(Arg.Any<CancellationToken>()).Returns(new HouseholdIncome());

        _calendarService.GetEventsAsync(Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            new CalendarEvent { Title = "Old trip", Date = new DateOnly(2025, 1, 1) },
            new CalendarEvent
            {
                Title = "Birthday",
                Date = new DateOnly(2020, 9, 1),
                NextOn = new DateOnly(2026, 9, 1),
                Recurrence = EventRecurrence.Yearly,
                SavingsTarget = 50m
            },
            new CalendarEvent
            {
                Title = "Trip", Date = new DateOnly(2026, 7, 1), NextOn = new DateOnly(2026, 7, 1)
            }
        }.ToAsyncEnumerable());
    }

    [Test]
    [Arguments(false, "Trip,Birthday")]
    [Arguments(true, "Trip,Birthday,Old trip")]
    public async Task GetEvents_GivesTheNextFirst(bool includePast, string expected)
    {
        // Act
        JsonElement events = await CallAsync("get_events", new { includePast });

        // Assert
        await Assert.That(string.Join(",", events.GetProperty("events").EnumerateArray()
            .Select(static x => x.GetProperty("title").GetString()))).IsEqualTo(expected);
    }

    [Test]
    public async Task GetPay_GivesThePayAndWhenItsNext()
    {
        // Arrange
        Income income = new()
        {
            AccountName = "Current",
            Key = "EXAMPLEEMPLOYER",
            Name = "Example Employer",
            Amount = 2400m,
            Kind = PayDayKind.LastWorkingDay,
            LastPaidOn = new DateOnly(2026, 5, 29)
        };

        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(new YourPay
        {
            Pay = income,
            FollowsPay = true,
            CurrentPeriod = new PayPeriod { Start = new DateOnly(2026, 5, 29), End = new DateOnly(2026, 6, 29) },
            PreviousPeriod = new PayPeriod { Start = new DateOnly(2026, 4, 30), End = new DateOnly(2026, 5, 28) }
        });

        _payPeriodsService.GetIncomesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { income }.ToAsyncEnumerable());

        // Act
        JsonElement pay = await CallAsync("get_pay");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pay.GetProperty("pay").GetProperty("payer").GetString()).IsEqualTo("Example Employer");
            await Assert.That(pay.GetProperty("pay").GetProperty("amount").GetDecimal()).IsEqualTo(2400m);
            await Assert.That(pay.GetProperty("nextPayOn").GetString()).IsEqualTo("2026-06-30");
            await Assert.That(pay.GetProperty("incomes").GetArrayLength()).IsEqualTo(1);
        }
    }

    [Test]
    public async Task GetPay_NoneFound_SaysSoAndHasNoNextDay()
    {
        // Arrange
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(new YourPay
        {
            CurrentPeriod = new PayPeriod { Start = new DateOnly(2026, 6, 1), End = new DateOnly(2026, 6, 30) },
            PreviousPeriod = new PayPeriod { Start = new DateOnly(2026, 5, 1), End = new DateOnly(2026, 5, 31) }
        });

        _payPeriodsService.GetIncomesAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Income>());

        // Act
        JsonElement pay = await CallAsync("get_pay");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pay.GetProperty("note").GetString()).Contains("hasn't picked up any pay");
            await Assert.That(pay.TryGetProperty("nextPayOn", out _)).IsFalse();
        }
    }
}
