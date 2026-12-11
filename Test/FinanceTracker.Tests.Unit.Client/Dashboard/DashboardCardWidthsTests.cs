using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Contracts.Dashboard;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

public class DashboardCardWidthsTests
{
    [Test]
    public async Task For_UsualOrder_KeepsEachCardsWidth()
    {
        // Act
        Dictionary<DashboardCard, DashboardCardWidth> widths = DashboardCardWidths.For(
            [DashboardCard.CashFlow, DashboardCard.TopSpending, DashboardCard.Accounts, DashboardCard.Budgets]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(widths[DashboardCard.CashFlow]).IsEqualTo(new DashboardCardWidth(12, 8));
            await Assert.That(widths[DashboardCard.TopSpending]).IsEqualTo(new DashboardCardWidth(12, 4));
            await Assert.That(widths[DashboardCard.Accounts]).IsEqualTo(new DashboardCardWidth(6, 6));
            await Assert.That(widths[DashboardCard.Budgets]).IsEqualTo(new DashboardCardWidth(6, 6));
        }
    }

    [Test]
    public async Task For_HalfCardWithoutANeighbour_FillsItsRow()
    {
        // Act, cash flow without top spending beside it, and accounts on its own before a full card
        Dictionary<DashboardCard, DashboardCardWidth> widths = DashboardCardWidths.For(
            [DashboardCard.CashFlow, DashboardCard.Accounts, DashboardCard.NetWorth, DashboardCard.Budgets]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(widths[DashboardCard.CashFlow]).IsEqualTo(new DashboardCardWidth(12, 12));
            await Assert.That(widths[DashboardCard.Accounts]).IsEqualTo(new DashboardCardWidth(12, 12));
            await Assert.That(widths[DashboardCard.NetWorth]).IsEqualTo(new DashboardCardWidth(12, 12));
            await Assert.That(widths[DashboardCard.Budgets]).IsEqualTo(new DashboardCardWidth(12, 12));
        }
    }

    [Test]
    public async Task For_NarrowCardsThatDontFitTogether_StartANewRow()
    {
        // Act, 8 then 6 on a desktop doesn't fit, so cash flow fills its row and accounts pairs with budgets
        Dictionary<DashboardCard, DashboardCardWidth> widths = DashboardCardWidths.For(
            [DashboardCard.CashFlow, DashboardCard.Accounts, DashboardCard.Budgets]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(widths[DashboardCard.CashFlow].Large).IsEqualTo(12);
            await Assert.That(widths[DashboardCard.Accounts].Large).IsEqualTo(6);
            await Assert.That(widths[DashboardCard.Budgets].Large).IsEqualTo(6);
        }
    }
}
