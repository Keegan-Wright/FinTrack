using FinanceTracker.Client.Components.Debts;
using FinanceTracker.Contracts.Debts;

namespace FinanceTracker.Tests.Unit.Client.Debts;

public class PayoffPlanTextTests
{
    [Test]
    public async Task DebtFree_EachOutcome_SaysWhenOrThatItNeverIs()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string paidOff = PayoffPlanText.DebtFree(Outcome(18, 1234m));
        string never = PayoffPlanText.DebtFree(new DebtPayoffOutcome());
        string nothing = PayoffPlanText.DebtFree(Outcome(0, 0m));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(paidOff).IsEqualTo("Debt free by Mar 2028");
            await Assert.That(never).IsEqualTo("Never debt free at these payments");
            await Assert.That(nothing).IsEqualTo("Nothing left to pay");
        }
    }

    [Test]
    public async Task Summary_PaidOff_SaysMonthsAndInterest()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string many = PayoffPlanText.Summary(Outcome(18, 1234m));
        string one = PayoffPlanText.Summary(Outcome(1, 0m));
        string never = PayoffPlanText.Summary(new DebtPayoffOutcome());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(many).IsEqualTo("18 months, £1,234.00 interest");
            await Assert.That(one).IsEqualTo("1 month, £0.00 interest");
            await Assert.That(never).IsEqualTo("A payment doesn't cover its interest");
        }
    }

    [Test]
    public async Task Against_SoonerAndCheaper_SaysBoth()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string? both = PayoffPlanText.Against(Outcome(18, 800m), Outcome(25, 1220m));
        string? onlyInterest = PayoffPlanText.Against(Outcome(18, 800m), Outcome(18, 900m));
        string? one = PayoffPlanText.Against(Outcome(17, 900m), Outcome(18, 900m));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(both).IsEqualTo("7 months sooner and £420.00 less interest than paying as you are");
            await Assert.That(onlyInterest).IsEqualTo("£100.00 less interest than paying as you are");
            await Assert.That(one).IsEqualTo("1 month sooner than paying as you are");
        }
    }

    [Test]
    public async Task Against_NoBetterOrNeverPaidOff_SaysNothingOrWhy()
    {
        // Act
        string? same = PayoffPlanText.Against(Outcome(18, 900m), Outcome(18, 900m));
        string? planNever = PayoffPlanText.Against(new DebtPayoffOutcome(), Outcome(18, 900m));
        string? nowNever = PayoffPlanText.Against(Outcome(18, 900m), new DebtPayoffOutcome());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(same).IsNull();
            await Assert.That(planNever).IsNull();
            await Assert.That(nowNever).IsEqualTo("Paying as you are, one debt is never paid off");
        }
    }

    [Test]
    public async Task KeepsRate_DealEnds_SaysTheRateIsKept()
    {
        // Arrange
        using CultureScope culture = new();
        DebtPayoffItem mortgage = Item(dealEndsOn: new DateOnly(2028, 3, 1));

        // Act
        string? withDeal = PayoffPlanText.KeepsRate(mortgage);
        string? withoutDeal = PayoffPlanText.KeepsRate(Item());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(withDeal).IsEqualTo("Its deal ends 1 Mar 2028, the plan keeps today's rate after");
            await Assert.That(withoutDeal).IsNull();
        }
    }

    [Test]
    public async Task GoesHereFirst_WithAndWithoutExtra_SaysWhatGoesThere()
    {
        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(PayoffPlanText.GoesHereFirst(100m)).IsEqualTo("The extra goes here first");
            await Assert.That(PayoffPlanText.GoesHereFirst(0m)).IsEqualTo("Paid off debts' payments go here first");
        }
    }

    [Test]
    public async Task MortgagesLeftOut_OneOrMore_Counts()
    {
        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(PayoffPlanText.MortgagesLeftOut(1)).IsEqualTo("1 mortgage left out");
            await Assert.That(PayoffPlanText.MortgagesLeftOut(2)).IsEqualTo("2 mortgages left out");
        }
    }

    /// <summary>
    /// Paid off <paramref name="months"/> after Sep 2026.
    /// </summary>
    internal static DebtPayoffOutcome Outcome(int months, decimal interest, params DebtPayoffItem[] debts) => new()
    {
        DebtFreeOn = new DateOnly(2026, 9, 1).AddMonths(months),
        Months = months,
        Interest = interest,
        ExtraGoesTo = debts.FirstOrDefault()?.DebtId,
        Debts = [..debts]
    };

    internal static DebtPayoffItem Item(string name = "Car loan", DateOnly? dealEndsOn = null) => new()
    {
        DebtId = Guid.NewGuid(),
        Name = name,
        Owed = 900m,
        InterestRate = 6m,
        MonthlyPayment = 100m,
        DealEndsOn = dealEndsOn,
        Forecast = DebtTextTests.Paying(10, new DateOnly(2027, 7, 1))
    };

    internal static DebtPayoffPlan Plan(PayoffStrategy strategy, decimal extra = 0m, int mortgagesLeftOut = 0,
        params DebtPayoffItem[] debts) => new()
    {
        Settings = new DebtPayoffSettings { Strategy = strategy, Extra = extra },
        Avalanche = Outcome(18, 800m, debts),
        Snowball = Outcome(19, 850m, debts),
        AsTheyAre = new DebtPayoffOutcome
        {
            DebtFreeOn = new DateOnly(2028, 10, 1),
            Months = 25,
            Interest = 1220m,
            Debts = [..debts]
        },
        MortgagesLeftOut = mortgagesLeftOut
    };
}
