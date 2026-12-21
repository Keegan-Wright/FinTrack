using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using static FinanceTracker.Tests.Unit.Domain.Budgeting.OneOffBudgetFixtures;

namespace FinanceTracker.Tests.Unit.Domain.Budgeting;

[Category("Domain")]
public class OneOffBudgetKeepOutTests
{
    private static readonly BudgetMonth June = new(2026, 6);

    [Test]
    public async Task ForMonth_KeepingOut_LeavesWhatTheTripCountsOutOfTheMonthlyBudget()
    {
        // Arrange, a trip covering eating out while it runs
        Budget eatingOut = EatingOutBudget();
        Budget trip = Trip(keepsOutOfMonthly: true, tagIds: [EatingOut.Id]);

        BankTransaction[] transactions =
        [
            Tagged(-30m, StartsOn.AddDays(2), EatingOut.Id),
            Tagged(-20m, EndsOn.AddDays(3), EatingOut.Id)
        ];

        // Act
        BudgetMonthResult result = Calculate(eatingOut, transactions, new OneOffBudgetKeepOut([trip]));

        // Assert
        await Assert.That(result.Spent).IsEqualTo(20m);
    }

    [Test]
    public async Task ForMonth_NotKeepingOut_CountsInBoth()
    {
        // Arrange
        Budget eatingOut = EatingOutBudget();
        Budget trip = Trip(keepsOutOfMonthly: false, tagIds: [EatingOut.Id]);
        BankTransaction[] transactions = [Tagged(-30m, StartsOn.AddDays(2), EatingOut.Id)];

        // Act
        BudgetMonthResult result = Calculate(eatingOut, transactions, new OneOffBudgetKeepOut([trip]));

        // Assert
        await Assert.That(result.Spent).IsEqualTo(30m);
    }

    [Test]
    public async Task ForMonth_KeepingOutASplit_TakesOnlyThePartsWithTheTripsTags()
    {
        // Arrange, one card payment. £40 of it for the holiday, £25 on eating out at home
        Budget everything = new(UserId, "Everything", [], [Account.Id], 500m, June, RolloverMode.None);
        Budget trip = Trip(keepsOutOfMonthly: true);
        BankTransaction payment = Split(StartsOn, (-40m, Holiday), (-25m, EatingOut));

        // Act
        BudgetMonthResult result = Calculate(everything, [payment], new OneOffBudgetKeepOut([trip]));

        // Assert
        await Assert.That(result.Spent).IsEqualTo(25m);
    }

    [Test]
    public async Task ForMonth_AOneOffBudget_Throws()
    {
        // Act & Assert
        await Assert.That(() => Calculate(Trip(), [], OneOffBudgetKeepOut.None)).Throws<ArgumentException>();
    }

    [Test]
    public async Task Unbudgeted_WhatATripCoversOnItsDays_IsBudgeted()
    {
        // Arrange
        Budget trip = Trip();

        BankTransaction[] transactions =
        [
            Tagged(-100m, StartsOn.AddDays(1), Holiday.Id),
            Tagged(-15m, EndsOn.AddDays(2), Holiday.Id)
        ];

        // Act
        decimal unbudgeted = BudgetCalculator.Unbudgeted([trip], transactions, June, TimeZoneInfo.Utc,
            PayCalendar.CalendarMonths);

        // Assert
        await Assert.That(unbudgeted).IsEqualTo(15m);
    }

    private static Budget EatingOutBudget() =>
        new(UserId, "Eating out", [EatingOut.Id], [], 200m, June, RolloverMode.None);

    private static BudgetMonthResult Calculate(Budget budget, IEnumerable<BankTransaction> transactions,
        OneOffBudgetKeepOut keepOut) =>
        BudgetCalculator.ForMonth(budget, transactions, June, TimeZoneInfo.Utc, EndsOn, PayCalendar.CalendarMonths,
            keepOut: keepOut)!;
}
