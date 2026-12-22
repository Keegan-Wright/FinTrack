using System.Text.Json;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class DayToolsTests : AiToolTestBase
{
    private static readonly DateTime Day = new(2026, 5, 31, 0, 0, 0, DateTimeKind.Utc);

    private readonly ICalendarService _calendarService = Substitute.For<ICalendarService>();
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();

    public DayToolsTests()
    {
        Services.AddSingleton(_calendarService);
        Services.AddSingleton(_transactionsService);

        _calendarService.GetMonthItemsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<CalendarItems>());

        _calendarService.GetMonthItemsAsync(5, 2026, Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            new CalendarItems
            {
                Date = Day,
                // The calendar's own, which mustn't be listed as well
                Transactions =
                [
                    new CalendarTransactionItem
                    {
                        Amount = -3m, Description = "Calendar coffee", TransactionType = "Debit", TransactionTime = Day
                    }
                ],
                Bills = [new CalendarBillItem { Name = "Gym", Amount = 30m, State = BillState.Paid }],
                Events = [new CalendarEventItem { Title = "Birthday", SavingsTarget = 50m, Notes = "Cake" }],
                Goals = [new CalendarGoalItem { Name = "Holiday", GoalCompletionDate = Day }],
                Debts = [new CalendarDebtItem { Name = "Car loan", Kind = CalendarDebtDate.PaidOff }]
            },
            new CalendarItems
            {
                Date = Day.AddDays(-1),
                Bills = [new CalendarBillItem { Name = "The day before", Amount = 1m, State = BillState.Paid }]
            }
        }.ToAsyncEnumerable());

        _transactionsService.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new[] { Transfer() }.ToAsyncEnumerable());
    }

    [Test]
    public async Task OneDay_HasEverythingOnItOnce()
    {
        // Act
        JsonElement days = await CallAsync("get_days", new { from = "2026-05-31" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Items(days)).IsEqualTo(
                "Bill Gym,Event Birthday,SavingsGoal Holiday,Debt Car loan,Transaction To savings");

            JsonElement transfer = days.GetProperty("items")[4];
            await Assert.That(transfer.GetProperty("amount").GetDecimal()).IsEqualTo(-100m);

            await Assert.That(transfer.GetProperty("details").GetString())
                .IsEqualTo("Transfer, not income or spending. Pending. Tagged Savings");

            await Assert.That(days.GetProperty("note").GetString()).Contains("never add the two");
        }
    }

    [Test]
    public async Task TwoMonths_LooksAtBoth()
    {
        // Act
        await CallAsync("get_days", new { from = "2026-05-31", to = "2026-06-02" });

        // Assert
        _calendarService.Received(1).GetMonthItemsAsync(5, 2026, Arg.Any<CancellationToken>());
        _calendarService.Received(1).GetMonthItemsAsync(6, 2026, Arg.Any<CancellationToken>());

        _transactionsService.Received(1).GetAllTransactionsAsync(
            Arg.Is<FilterTransactions>(x => x.FromDate == Day && x.ToDate == Day.AddDays(3).AddTicks(-1)),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SomeKinds_LeavesTheRestOut()
    {
        // Act
        JsonElement days = await CallAsync("get_days", new { from = "2026-05-31", kinds = new[] { "Event", "Bill" } });

        // Assert
        _transactionsService.DidNotReceiveWithAnyArgs().GetAllTransactionsAsync(null!, CancellationToken.None);
        await Assert.That(Items(days)).IsEqualTo("Bill Gym,Event Birthday");
    }

    [Test]
    [Arguments("2026-01-01", "2026-01-31", false)]
    [Arguments("2026-01-01", "2026-02-01", true)]
    [Arguments("2026-01-02", "2026-01-01", true)]
    public async Task TooManyDaysOrBackwards_IsRefused(string from, string to, bool refused)
    {
        // Act
        JsonElement result = await CallAsync("get_days", new { from, to });

        // Assert
        await Assert.That(result.TryGetProperty("problem", out _)).IsEqualTo(refused);
    }

    private static string Items(JsonElement days) => string.Join(",", days.GetProperty("items").EnumerateArray()
        .Select(static x => $"{x.GetProperty("kind").GetString()} {x.GetProperty("name").GetString()}"));

    private static Transaction Transfer() => new()
    {
        TransactionId = Guid.NewGuid(),
        Description = "To savings",
        TransactionType = "DEBIT",
        TransactionCategory = "TRANSFER",
        Amount = -100m,
        Currency = "GBP",
        TransactionTime = Day.AddHours(12),
        Pending = true,
        Tags = ["Savings"],
        AccountName = "Current account",
        CountsAsIncomeOrSpending = false
    };
}
