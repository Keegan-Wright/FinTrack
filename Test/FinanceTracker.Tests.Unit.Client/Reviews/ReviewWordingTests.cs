using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Tests.Unit.Client.Reviews;

public class ReviewWordingTests
{
    [Test]
    public async Task Highlight_AboveAverage_SaysByHowMuch()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string text = ReviewWording.Highlight(new ReviewHighlight
        {
            Category = "Eating out", ThisPeriod = 180m, Average = 130m, ChangePercent = 38
        });

        // Assert
        await Assert.That(text).IsEqualTo("Eating out £180.00, 38% above your 6 month average");
    }

    [Test]
    public async Task Highlight_NotUsuallySpentOn_SaysSo()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string text = ReviewWording.Highlight(new ReviewHighlight { Category = "Holiday", ThisPeriod = 400m });

        // Assert
        await Assert.That(text).IsEqualTo("Holiday £400.00, not usually spent on");
    }

    [Test]
    [Arguments(214, "£214.00 under budget")]
    [Arguments(-35, "£35.00 over budget")]
    public async Task BudgetsLeft_SaysUnderOrOver(decimal left, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act, Assert
        await Assert.That(ReviewWording.BudgetsLeft(left)).IsEqualTo(expected);
    }

    [Test]
    public async Task BillChange_PriceWentUp_SaysFromAndTo()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string text = ReviewWording.BillChange(new ReviewBillChange
        {
            Name = "Streaming", Kind = ReviewBillChangeKind.PriceChanged, On = new DateOnly(2026, 3, 8),
            From = 10.99m, Amount = 12.99m
        });

        // Assert
        await Assert.That(text).IsEqualTo("Went up from £10.99 to £12.99 on 8 Mar");
    }

    [Test]
    public async Task NetWorthChange_WithoutTheStart_IsNull()
    {
        // Act, Assert
        await Assert.That(ReviewWording.NetWorthChange(null, 1000m)).IsNull();
    }

    [Test]
    public async Task Headline_WithBudgetsAndNetWorth_SaysBoth()
    {
        // Arrange
        using CultureScope culture = new();
        MonthlyReview review = new()
        {
            Month = new DateOnly(2026, 10, 1),
            Budgets = [new ReviewBudget { Name = "Groceries" }],
            BudgetsLeft = 214m,
            NetWorthStart = 10000m,
            NetWorthEnd = 11050m
        };

        // Act, Assert
        await Assert.That(ReviewWording.Headline(review))
            .IsEqualTo("October: £214.00 under budget, net worth up £1,050.00");
    }

    [Test]
    public async Task Headline_WithoutBudgetsOrNetWorth_SaysMoneyInAndOut()
    {
        // Arrange
        using CultureScope culture = new();
        MonthlyReview review = new() { Month = new DateOnly(2026, 10, 1), MoneyIn = 2400m, MoneyOut = 2100m };

        // Act, Assert
        await Assert.That(ReviewWording.Headline(review)).IsEqualTo("October: £2,400.00 in, £2,100.00 out");
    }

    [Test]
    public async Task YearName_TaxYear_NamesBothYears()
    {
        // Act
        string name = ReviewWording.YearName(new YearInReview
        {
            Start = new DateOnly(2026, 4, 6), End = new DateOnly(2027, 4, 5), IsTaxYear = true
        });

        // Assert
        await Assert.That(name).IsEqualTo("2026 to 2027 tax year");
    }
}
