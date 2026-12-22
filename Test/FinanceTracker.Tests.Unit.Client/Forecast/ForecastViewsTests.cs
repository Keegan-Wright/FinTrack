using FinanceTracker.Client.Components.Forecast;
using FinanceTracker.Contracts.Forecasting;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Client.Forecast;

public class ForecastViewsTests
{
    private static readonly DateOnly Until = new(2026, 3, 20);

    [Test]
    public async Task BalanceOn_EachView_GivesItsBalance()
    {
        // Arrange, the 16th, after rent and the move to the saver
        ForecastDay day = Forecasts.Spring().Days[2];

        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(ForecastViews.BalanceOn(day, ForecastViews.Spending)).IsEqualTo(70m);
            await Assert.That(ForecastViews.BalanceOn(day, ForecastViews.Everything)).IsEqualTo(5_170m);

            await Assert.That(ForecastViews.BalanceOn(day, ForecastViews.Account(Forecasts.SaverId)))
                .IsEqualTo(5_100m);
        }
    }

    [Test]
    public async Task Rows_Spending_ListsDaysWithMoneyInOrOutAndLeavesBudgetsAndSavingsOut()
    {
        // Act
        IReadOnlyList<ForecastDayRow> rows = ForecastViews.Rows(Forecasts.Spring(), ForecastViews.Spending, Until);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(rows.Select(static x => x.Date.Day)).IsEquivalentTo([15, 16, 18],
                CollectionOrdering.Matching);

            await Assert.That(rows.SelectMany(static x => x.Lines).Select(static x => x.Name))
                .IsEquivalentTo(["Rent", "Saving", "Pay"], CollectionOrdering.Matching);

            await Assert.That(rows[1].Lines.Single().To).IsEqualTo("Saver");
            await Assert.That(rows[1].Balance).IsEqualTo(70m);
        }
    }

    [Test]
    public async Task Rows_OneAccount_ShowsMovesIntoItAsMoneyIn()
    {
        // Act
        IReadOnlyList<ForecastDayRow> rows =
            ForecastViews.Rows(Forecasts.Spring(), ForecastViews.Account(Forecasts.SaverId), Until);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(rows.Select(static x => x.Date.Day)).IsEquivalentTo([16, 17],
                CollectionOrdering.Matching);

            await Assert.That(rows[0].Lines.Single().Amount).IsEqualTo(100m);
            await Assert.That(rows[0].Lines.Single().From).IsEqualTo("Current");
            await Assert.That(rows[1].Lines.Single().From).IsNull();
        }
    }

    [Test]
    public async Task Rows_Until_StopsThere()
    {
        // Act
        IReadOnlyList<ForecastDayRow> rows =
            ForecastViews.Rows(Forecasts.Spring(), ForecastViews.Everything, new DateOnly(2026, 3, 16));

        // Assert
        await Assert.That(rows.Select(static x => x.Date.Day)).IsEquivalentTo([15, 16], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("Current", "Saver", "Payday allocation · Current to Saver")]
    [Arguments(null, "Saver", "Payday allocation · to Saver")]
    [Arguments("Current", null, "Payday allocation · Current")]
    [Arguments(null, null, "Payday allocation")]
    public async Task Detail_SaysTheKindAndAccounts(string? from, string? to, string expected) =>
        await Assert.That(ForecastText.Detail(new ForecastLine("Saving", -100m, ForecastItemKind.PaydaySplit, from,
            to))).IsEqualTo(expected);
}
