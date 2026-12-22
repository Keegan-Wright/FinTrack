using Bunit;
using FinanceTracker.Client.Components.Dashboard;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

public class SafeToSpendCardTests : ComponentTestBase
{
    [Test]
    public async Task Render_PayToGoBy_SaysWhatsSafeEachDayUntilPayday()
    {
        // Arrange
        using CultureScope culture = new();

        SafeToSpend forecast = new(24m, new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25), 212m,
            new DateOnly(2026, 12, 21), GoesBelowZero: false, HasAccounts: true);

        // Act
        IRenderedComponent<SafeToSpendCard> cut = Render<SafeToSpendCard>(p => p.Add(x => x.Forecast, forecast));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Until payday on Fri 25 Dec");
            await Assert.That(cut.Markup).Contains("£24.00");
            await Assert.That(cut.Markup).Contains("a day");
            await Assert.That(cut.Markup).Contains("Lowest £212.00 on Mon 21 Dec");
            await Assert.That(cut.Markup).DoesNotContain("below");
            await Assert.That(cut.FindAll("a[href='Forecast']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_NoPay_RunsToTheEndOfTheMonth()
    {
        // Arrange
        using CultureScope culture = new();

        SafeToSpend forecast = new(10m, new DateOnly(2026, 12, 31), null, 300m, new DateOnly(2026, 12, 4),
            GoesBelowZero: false, HasAccounts: true);

        // Act
        IRenderedComponent<SafeToSpendCard> cut = Render<SafeToSpendCard>(p => p.Add(x => x.Forecast, forecast));

        // Assert
        await Assert.That(cut.Markup).Contains("Until the end of December");
    }

    [Test]
    public async Task Render_GoesBelowZero_WarnsInRed()
    {
        // Arrange
        using CultureScope culture = new();

        SafeToSpend forecast = new(0m, new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25), -150m,
            new DateOnly(2026, 12, 21), GoesBelowZero: true, HasAccounts: true);

        // Act
        IRenderedComponent<SafeToSpendCard> cut = Render<SafeToSpendCard>(p => p.Add(x => x.Forecast, forecast));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Your balance is forecast to go below £0.00 before payday.");
            await Assert.That(cut.FindAll(".mud-error-text").Count).IsGreaterThanOrEqualTo(2);
        }
    }

    [Test]
    public async Task Render_NoAccounts_SaysToConnectOne()
    {
        // Arrange
        SafeToSpend forecast = new(0m, new DateOnly(2026, 12, 31), null, 0m, new DateOnly(2026, 12, 4),
            GoesBelowZero: false, HasAccounts: false);

        // Act
        IRenderedComponent<SafeToSpendCard> cut = Render<SafeToSpendCard>(p => p.Add(x => x.Forecast, forecast));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Connect a bank account to see what's safe to spend until payday.");
            await Assert.That(cut.FindAll("a[href='Forecast']")).IsEmpty();
        }
    }
}
