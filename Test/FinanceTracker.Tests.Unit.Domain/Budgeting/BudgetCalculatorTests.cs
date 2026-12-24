using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Tests.Unit.Domain.Budgeting;

[Category("Domain")]
public class BudgetCalculatorTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Account = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");
    private static readonly BankAccount Joint = new(UserId, Guid.NewGuid(), "acc-2", "TRANSACTION", "Joint", "GBP");
    private static readonly Guid Shopping = Guid.NewGuid();
    private static readonly Guid Gaming = Guid.NewGuid();
    private static readonly BudgetMonth January = new(2026, 1);
    private static readonly BudgetMonth February = new(2026, 2);
    private static readonly BudgetMonth March = new(2026, 3);
    private static readonly DateOnly MidMarch = new(2026, 3, 15);

    [Test]
    public async Task ForMonth_SpentIsMoneyOutLessRefunds()
    {
        // Arrange
        Budget budget = Budget(RolloverMode.None);

        BankTransaction[] transactions =
        [
            Tagged(-30m, new DateTime(2026, 3, 2), Shopping),
            Tagged(-10m, new DateTime(2026, 3, 5), Shopping),
            Tagged(10m, new DateTime(2026, 3, 9), Shopping)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, transactions, March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(30m);
            await Assert.That(result.Remaining).IsEqualTo(70m);
        }
    }

    [Test]
    public async Task ForMonth_MoreInThanOut_StopsAtNothingSpent()
    {
        // Arrange, money in carrying the tag outweighs what went out
        Budget budget = Budget(RolloverMode.CarryUnderspend);

        BankTransaction[] transactions =
        [
            Tagged(-30m, new DateTime(2026, 3, 2), Shopping),
            Tagged(1200m, new DateTime(2026, 3, 9), Shopping)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, transactions, March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(0m);
            await Assert.That(result.Remaining).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task ForMonth_PendingCountsAndIsShownSeparately()
    {
        // Arrange
        Budget budget = Budget(RolloverMode.None);

        BankTransaction[] transactions =
        [
            Tagged(-30m, new DateTime(2026, 3, 2), Shopping),
            Pending(-12m, new DateTime(2026, 3, 14), Shopping)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, transactions, March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(42m);
            await Assert.That(result.Pending).IsEqualTo(12m);
        }
    }

    [Test]
    public async Task ForMonth_TransfersAndOtherTagsAndMonths_DontCount()
    {
        // Arrange
        Budget budget = Budget(RolloverMode.None);
        BankTransaction transfer = Tagged(-50m, new DateTime(2026, 3, 3), Shopping);
        transfer.DecideTransfer(TransferInfo.FromRule(TransferDecision.Transfer, Guid.NewGuid(), DateTime.UtcNow));

        BankTransaction[] transactions =
        [
            transfer,
            Tagged(-20m, new DateTime(2026, 3, 4), Gaming),
            Tagged(-15m, new DateTime(2026, 2, 27), Shopping)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, transactions, March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(0m);
    }

    [Test]
    [Arguments(RolloverMode.None, 0)]
    [Arguments(RolloverMode.CarryUnderspend, 40)]
    [Arguments(RolloverMode.CarryBoth, 40)]
    public async Task ForMonth_Underspent_CarriesByTheMode(RolloverMode mode, int carried)
    {
        // Arrange, £60 of £100 spent in February
        Budget budget = Budget(mode, from: February);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-60m, new DateTime(2026, 2, 10), Shopping)], March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.CarriedIn).IsEqualTo((decimal)carried);
            await Assert.That(result.Available).IsEqualTo(100m + carried);
        }
    }

    [Test]
    [Arguments(RolloverMode.None, 0)]
    [Arguments(RolloverMode.CarryUnderspend, 0)]
    [Arguments(RolloverMode.CarryBoth, -30)]
    public async Task ForMonth_Overspent_CarriesByTheMode(RolloverMode mode, int carried)
    {
        // Arrange, £130 of £100 spent in February
        Budget budget = Budget(mode, from: February);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-130m, new DateTime(2026, 2, 10), Shopping)], March);

        // Assert
        await Assert.That(result.CarriedIn).IsEqualTo((decimal)carried);
    }

    [Test]
    public async Task ForMonth_RolloverRunsThroughEveryMonthWithItsOwnLimit()
    {
        // Arrange, nothing spent. £100 in January, £50 from February
        Budget budget = Budget(RolloverMode.CarryUnderspend, from: January);
        budget.ChangeLimit(50m, February);

        // Act
        BudgetMonthResult result = Calculate(budget, [], March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Limit).IsEqualTo(50m);
            await Assert.That(result.CarriedIn).IsEqualTo(150m);
        }
    }

    [Test]
    public async Task ForMonth_PayPeriods_CountFromPayToPay()
    {
        // Arrange, paid Friday 27 Feb, so March runs to Monday 30 March, 32 days, and the 15th is day 17
        Budget budget = Budget(RolloverMode.None, from: February);
        PayCalendar calendar = new(PayPattern.LastWorkingDay, [new DateOnly(2026, 2, 27)], MidMarch);
        BankTransaction afterPay = Tagged(-30m, new DateTime(2026, 2, 28), Shopping);
        BankTransaction beforePay = Tagged(-20m, new DateTime(2026, 2, 26), Shopping);

        // Act
        BudgetMonthResult result = BudgetCalculator.ForMonth(budget, [afterPay, beforePay], March, TimeZoneInfo.Utc,
            MidMarch, calendar)!;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(30m);
            await Assert.That(result.ExpectedByNow).IsEqualTo(53.12m);
        }
    }

    [Test]
    public async Task ForMonth_MidMonth_ExpectsAStraightLine()
    {
        // Arrange, £60 spent by the 15th of 31 days
        Budget budget = Budget(RolloverMode.None);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-60m, new DateTime(2026, 3, 10), Shopping)], March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.ExpectedByNow).IsEqualTo(48.39m);
            await Assert.That(result.OnPace).IsFalse();
        }
    }

    [Test]
    public async Task ForMonth_MidMonth_IsOnPaceForWhatItsPaceComesTo()
    {
        // Arrange, £60 spent by the 15th of 31 days
        Budget budget = Budget(RolloverMode.None);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-60m, new DateTime(2026, 3, 10), Shopping)], March);

        // Assert, £124 by the 31st, over the £100
        using (Assert.Multiple())
        {
            await Assert.That(result.DaysIn).IsEqualTo(15);
            await Assert.That(result.Days).IsEqualTo(31);
            await Assert.That(result.OnPaceFor).IsEqualTo(124m);
            await Assert.That(result.GoingOver).IsTrue();
        }
    }

    [Test]
    public async Task ForMonth_PaceUnderTheLimit_IsntGoingOver()
    {
        // Arrange, £40 by the 15th of 31 days
        Budget budget = Budget(RolloverMode.None);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-40m, new DateTime(2026, 3, 10), Shopping)], March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.OnPaceFor).IsEqualTo(82.67m);
            await Assert.That(result.GoingOver).IsFalse();
        }
    }

    [Test]
    public async Task ForMonth_InTheFirstDays_IsntGoingOverYet()
    {
        // Arrange, £60 spent on the 2nd of 31 days
        Budget budget = Budget(RolloverMode.None);

        // Act
        BudgetMonthResult result = BudgetCalculator.ForMonth(budget,
            [Tagged(-60m, new DateTime(2026, 3, 2), Shopping)], March, TimeZoneInfo.Utc, new DateOnly(2026, 3, 2),
            PayCalendar.CalendarMonths)!;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.OnPaceFor).IsEqualTo(930m);
            await Assert.That(result.GoingOver).IsFalse();
        }
    }

    [Test]
    public async Task ForMonth_AlreadyOver_IsntGoingOver()
    {
        // Arrange, £120 of £100 already spent
        Budget budget = Budget(RolloverMode.None);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-120m, new DateTime(2026, 3, 10), Shopping)], March);

        // Assert
        await Assert.That(result.GoingOver).IsFalse();
    }

    [Test]
    public async Task ForMonth_PastMonth_IsOnPaceForWhatWasSpent()
    {
        // Arrange
        Budget budget = Budget(RolloverMode.None, from: February);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-90m, new DateTime(2026, 2, 10), Shopping)], February);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.DaysIn).IsEqualTo(28);
            await Assert.That(result.OnPaceFor).IsEqualTo(90m);
            await Assert.That(result.GoingOver).IsFalse();
        }
    }

    [Test]
    public async Task ForMonth_PastMonth_ExpectsAllOfIt() =>
        await Assert.That(Calculate(Budget(RolloverMode.None, from: February), [], February).ExpectedByNow)
            .IsEqualTo(100m);

    [Test]
    public async Task ForMonth_BeforeTheBudgetStarted_IsNull() =>
        await Assert.That(BudgetCalculator.ForMonth(Budget(RolloverMode.None), [], February, TimeZoneInfo.Utc,
            MidMarch, PayCalendar.CalendarMonths)).IsNull();

    [Test]
    public async Task ForMonth_InEveryBudgetItsTagsAreIn()
    {
        // Arrange
        Budget shopping = Budget(RolloverMode.None);
        Budget gaming = new(UserId, "Gaming", [Gaming], [], 50m, March, RolloverMode.None);
        BankTransaction[] transactions = [Tagged(-20m, new DateTime(2026, 3, 4), Shopping, Gaming)];

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(Calculate(shopping, transactions, March).Spent).IsEqualTo(20m);
            await Assert.That(Calculate(gaming, transactions, March).Spent).IsEqualTo(20m);
        }
    }

    [Test]
    public async Task Unbudgeted_MoneyOutNoBudgetCovers()
    {
        // Arrange
        Budget budget = Budget(RolloverMode.None);

        BankTransaction[] transactions =
        [
            Tagged(-30m, new DateTime(2026, 3, 2), Shopping),
            Tagged(-25m, new DateTime(2026, 3, 3)),
            Tagged(-5m, new DateTime(2026, 3, 4), Gaming),
            Income(2000m, new DateTime(2026, 3, 25))
        ];

        // Act
        decimal unbudgeted = BudgetCalculator.Unbudgeted([budget], transactions, March, TimeZoneInfo.Utc,
            PayCalendar.CalendarMonths);

        // Assert, the salary isn't a refund so it doesn't hide the spending
        await Assert.That(unbudgeted).IsEqualTo(30m);
    }

    [Test]
    public async Task Unbudgeted_RefundsReduceIt_DownToNothing()
    {
        // Arrange, a card refund comes back as a purchase
        BankTransaction[] partlyRefunded =
            [Tagged(-25m, new DateTime(2026, 3, 3)), Tagged(10m, new DateTime(2026, 3, 9))];

        BankTransaction[] overRefunded =
            [Tagged(-5m, new DateTime(2026, 3, 3)), Tagged(40m, new DateTime(2026, 3, 9))];

        // Act
        decimal partly = BudgetCalculator.Unbudgeted([], partlyRefunded, March, TimeZoneInfo.Utc,
            PayCalendar.CalendarMonths);

        decimal over = BudgetCalculator.Unbudgeted([], overRefunded, March, TimeZoneInfo.Utc,
            PayCalendar.CalendarMonths);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(partly).IsEqualTo(15m);
            await Assert.That(over).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task ForMonth_ASplitTransaction_CountsOnlyThePartsWithTheBudgetsTags()
    {
        // Arrange
        CustomClassification groceries = new(UserId, "Groceries");
        CustomClassification household = new(UserId, "Household");
        Budget budget = new(UserId, "Groceries", [groceries.Id], [], 100m, March, RolloverMode.None);
        BankTransaction shop = Split(new DateTime(2026, 3, 2), (-60m, groceries), (-30m, household), (-10m, null));

        // Act
        BudgetMonthResult result = Calculate(budget, [shop], March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(60m);
    }

    [Test]
    public async Task ForMonth_ASplitTransaction_CountsEachPartTowardsItsOwnBudget()
    {
        // Arrange, £20 of shopping and £50 on themselves in one payment
        CustomClassification shopping = new(UserId, "Shopping");
        CustomClassification personal = new(UserId, "Personal");
        Budget shoppingBudget = new(UserId, "Shopping", [shopping.Id], [], 100m, March, RolloverMode.None);
        Budget personalBudget = new(UserId, "Personal", [personal.Id], [], 100m, March, RolloverMode.None);
        BankTransaction payment = Split(new DateTime(2026, 3, 2), (-20m, shopping), (-50m, personal));

        // Act
        BudgetMonthResult shoppingResult = Calculate(shoppingBudget, [payment], March);
        BudgetMonthResult personalResult = Calculate(personalBudget, [payment], March);

        decimal unbudgeted = BudgetCalculator.Unbudgeted([shoppingBudget, personalBudget], [payment], March,
            TimeZoneInfo.Utc, PayCalendar.CalendarMonths);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(shoppingResult.Spent).IsEqualTo(20m);
            await Assert.That(personalResult.Spent).IsEqualTo(50m);
            await Assert.That(unbudgeted).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task Unbudgeted_ASplitTransaction_CountsThePartsNoBudgetCovers()
    {
        // Arrange
        CustomClassification groceries = new(UserId, "Groceries");
        CustomClassification household = new(UserId, "Household");
        Budget budget = new(UserId, "Groceries", [groceries.Id], [], 100m, March, RolloverMode.None);
        BankTransaction shop = Split(new DateTime(2026, 3, 2), (-60m, groceries), (-30m, household), (-10m, null));

        // Act
        decimal unbudgeted = BudgetCalculator.Unbudgeted([budget], [shop], March, TimeZoneInfo.Utc,
            PayCalendar.CalendarMonths);

        // Assert
        await Assert.That(unbudgeted).IsEqualTo(40m);
    }

    [Test]
    public async Task ForMonth_AnAccountWithoutTags_CountsAllSpendingOnItAndNothingElse()
    {
        // Arrange
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);

        BankTransaction[] transactions =
        [
            OnJoint(-30m, new DateTime(2026, 3, 2)),
            OnJoint(-20m, new DateTime(2026, 3, 3), Shopping),
            Tagged(-50m, new DateTime(2026, 3, 4), Shopping)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, transactions, March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(50m);
    }

    [Test]
    public async Task ForMonth_AnAccountWithoutTags_RefundsCountButOtherMoneyInDoesnt()
    {
        // Arrange, salary paid into the joint account mustn't cancel what was spent from it
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);

        BankTransaction[] transactions =
        [
            OnJoint(-100m, new DateTime(2026, 3, 2)),
            OnJoint(20m, new DateTime(2026, 3, 5)),
            Income(1500m, new DateTime(2026, 3, 25), Joint)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, transactions, March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(80m);
    }

    [Test]
    public async Task ForMonth_TagsAndAnAccount_CountsTaggedSpendingOnTheAccountOnly()
    {
        // Arrange
        Budget budget = new(UserId, "Joint shopping", [Shopping], [Joint.Id], 400m, March, RolloverMode.None);

        BankTransaction[] transactions =
        [
            OnJoint(-30m, new DateTime(2026, 3, 2), Shopping),
            OnJoint(-10m, new DateTime(2026, 3, 3)),
            Tagged(-40m, new DateTime(2026, 3, 4), Shopping)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, transactions, March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(30m);
    }

    [Test]
    public async Task ForMonth_TagsAndAnAccount_CountsASplitsTaggedPartsOnTheAccountOnly()
    {
        // Arrange
        CustomClassification groceries = new(UserId, "Groceries");
        CustomClassification household = new(UserId, "Household");
        Budget budget = new(UserId, "Joint groceries", [groceries.Id], [Joint.Id], 100m, March, RolloverMode.None);
        BankTransaction onJoint = Split(Joint, new DateTime(2026, 3, 2), (-60m, groceries), (-30m, household));
        BankTransaction onMain = Split(new DateTime(2026, 3, 3), (-25m, groceries), (-5m, household));

        // Act
        BudgetMonthResult result = Calculate(budget, [onJoint, onMain], March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(60m);
    }

    [Test]
    public async Task ForMonth_AnAccountWithoutTags_CountsPendingAndLeavesOutTransfers()
    {
        // Arrange
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);
        BankTransaction pending = Import(Joint, -12m, new DateTime(2026, 3, 14), true, "PURCHASE", []);
        BankTransaction transfer = OnJoint(-500m, new DateTime(2026, 3, 3));
        transfer.DecideTransfer(TransferInfo.FromRule(TransferDecision.Transfer, Guid.NewGuid(), DateTime.UtcNow));

        // Act
        BudgetMonthResult result = Calculate(budget, [OnJoint(-30m, new DateTime(2026, 3, 2)), pending, transfer],
            March);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(42m);
            await Assert.That(result.Pending).IsEqualTo(12m);
        }
    }

    [Test]
    public async Task ForMonth_ABudgetCoveringNothing_CountsNothing()
    {
        // Arrange, its only account gone and no tags, which mustn't mean everything
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);
        budget.RemoveAccount(Joint.Id);

        // Act
        BudgetMonthResult result = Calculate(budget, [Tagged(-30m, new DateTime(2026, 3, 2))], March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(0m);
    }

    [Test]
    public async Task ForMonth_AHiddenCopyFillingAGap_CountsAsTheShownJointAccount()
    {
        // Arrange, the joint account merged with the main account's copy hidden, which fills a gap in it
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);
        BankTransaction filling = Tagged(-40m, new DateTime(2026, 3, 4));
        Dictionary<Guid, Guid> shownCopies = new() { [Account.Id] = Joint.Id };

        // Act
        BudgetMonthResult? withCopies = BudgetCalculator.ForMonth(budget,
            [OnJoint(-30m, new DateTime(2026, 3, 2)), filling], March, TimeZoneInfo.Utc, MidMarch,
            PayCalendar.CalendarMonths, shownCopies);

        // Assert
        await Assert.That(withCopies!.Spent).IsEqualTo(70m);
    }

    [Test]
    public async Task ForMonth_CountingTransfersOut_CountsMoneyMovedToOtherAccountsOnly()
    {
        // Arrange, the joint account pays the main account's bills by moving money to it, and moves some into savings
        // it also covers
        BankAccount savings = new(UserId, Guid.NewGuid(), "acc-3", "SAVINGS", "Savings", "GBP");
        Budget budget = new(UserId, "Joint account", [], [Joint.Id, savings.Id], 1500m, March, RolloverMode.None);
        budget.CountTransfersOut(true);
        BankTransaction toMain = MovedTo(Account, -200m, new DateTime(2026, 3, 2));
        BankTransaction toSavings = MovedTo(savings, -300m, new DateTime(2026, 3, 3));
        BankTransaction toHousehold = OnJoint(-50m, new DateTime(2026, 3, 4));
        toHousehold.DecideTransfer(TransferInfo.WithHouseholdMember(Guid.NewGuid(), DateTime.UtcNow));

        // Act
        BudgetMonthResult result = Calculate(budget, [toMain, toSavings, toHousehold], March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(250m);
    }

    [Test]
    public async Task ForMonth_NotCountingTransfersOut_LeavesThemOut()
    {
        // Arrange
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);

        // Act
        BudgetMonthResult result = Calculate(budget, [MovedTo(Account, -200m, new DateTime(2026, 3, 2))], March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(0m);
    }

    [Test]
    public async Task ForMonth_CountingTransfersOut_LeavesOutMoneyMovedIn()
    {
        // Arrange
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);
        budget.CountTransfersOut(true);
        BankTransaction movedIn = OnJoint(500m, new DateTime(2026, 3, 2));
        movedIn.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, Account.Id, DateTime.UtcNow));

        // Act
        BudgetMonthResult result = Calculate(budget, [OnJoint(-30m, new DateTime(2026, 3, 3)), movedIn], March);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(30m);
    }

    [Test]
    public async Task Unbudgeted_AnAccountWithoutTags_CoversEverythingOnIt()
    {
        // Arrange
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);

        BankTransaction[] transactions =
            [OnJoint(-30m, new DateTime(2026, 3, 2)), Tagged(-25m, new DateTime(2026, 3, 3))];

        // Act
        decimal unbudgeted = BudgetCalculator.Unbudgeted([budget], transactions, March, TimeZoneInfo.Utc,
            PayCalendar.CalendarMonths);

        // Assert
        await Assert.That(unbudgeted).IsEqualTo(25m);
    }

    [Test]
    public async Task Unbudgeted_TagsOnAnAccount_CoverTheTagsOnThatAccountOnly()
    {
        // Arrange
        Budget budget = new(UserId, "Joint shopping", [Shopping], [Joint.Id], 400m, March, RolloverMode.None);

        BankTransaction[] transactions =
            [OnJoint(-30m, new DateTime(2026, 3, 2), Shopping), Tagged(-40m, new DateTime(2026, 3, 3), Shopping)];

        // Act
        decimal unbudgeted = BudgetCalculator.Unbudgeted([budget], transactions, March, TimeZoneInfo.Utc,
            PayCalendar.CalendarMonths);

        // Assert
        await Assert.That(unbudgeted).IsEqualTo(40m);
    }

    [Test]
    public async Task Unbudgeted_ABudgetCoveringNothing_CoversNothing()
    {
        // Arrange
        Budget budget = new(UserId, "Joint account", [], [Joint.Id], 1500m, March, RolloverMode.None);
        budget.RemoveAccount(Joint.Id);

        // Act
        decimal unbudgeted = BudgetCalculator.Unbudgeted([budget], [Tagged(-30m, new DateTime(2026, 3, 2))], March,
            TimeZoneInfo.Utc, PayCalendar.CalendarMonths);

        // Assert
        await Assert.That(unbudgeted).IsEqualTo(30m);
    }

    /// <summary>
    /// Money moved from the joint account to <paramref name="to"/>, matched as a transfer.
    /// </summary>
    [Test]
    public async Task SpentByMonth_GivesEveryMonthFromTheFirst()
    {
        // Arrange, nothing spent in February
        Budget budget = Budget(RolloverMode.CarryUnderspend, January);

        BankTransaction[] transactions =
        [
            Tagged(-30m, new DateTime(2026, 1, 5), Shopping),
            Tagged(-15m, new DateTime(2026, 1, 20), Shopping),
            Tagged(5m, new DateTime(2026, 1, 22), Shopping),
            Tagged(-60m, new DateTime(2026, 3, 2), Shopping)
        ];

        // Act
        Dictionary<BudgetMonth, decimal> spent = BudgetCalculator.SpentByMonth(budget, transactions, February,
            TimeZoneInfo.Utc, PayCalendar.CalendarMonths);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(spent.Count).IsEqualTo(2);
            await Assert.That(spent[January]).IsEqualTo(40m);
            await Assert.That(spent[February]).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task SpentByMonth_OneOffBudget_Throws()
    {
        // Arrange
        Budget trip = OneOffBudgetFixtures.Trip();

        // Act
        Func<Dictionary<BudgetMonth, decimal>> act = () =>
            BudgetCalculator.SpentByMonth(trip, [], March, TimeZoneInfo.Utc, PayCalendar.CalendarMonths);

        // Assert
        await Assert.That(act).Throws<ArgumentException>();
    }

    [Test]
    [Arguments(RolloverMode.CarryUnderspend)]
    [Arguments(RolloverMode.CarryBoth)]
    public async Task ForMonth_EarlierMonthsSpentGiven_MatchesWorkingThemOutFromTransactions(RolloverMode mode)
    {
        // Arrange, overspent in January, under in February
        Budget budget = Budget(mode, January);

        BankTransaction[] earlier =
        [
            Tagged(-130m, new DateTime(2026, 1, 5), Shopping),
            Tagged(-20m, new DateTime(2026, 2, 10), Shopping),
            Tagged(4m, new DateTime(2026, 2, 12), Shopping)
        ];

        BankTransaction[] inMarch =
        [
            Tagged(-25m, new DateTime(2026, 3, 3), Shopping),
            Pending(-5m, new DateTime(2026, 3, 14), Shopping)
        ];

        Dictionary<BudgetMonth, decimal> spentBefore = BudgetCalculator.SpentByMonth(budget, earlier, February,
            TimeZoneInfo.Utc, PayCalendar.CalendarMonths);

        // Act
        BudgetMonthResult fromTransactions = Calculate(budget, [.. earlier, .. inMarch], March);

        BudgetMonthResult fromSpentBefore = BudgetCalculator.ForMonth(budget, inMarch, March, TimeZoneInfo.Utc,
            MidMarch, PayCalendar.CalendarMonths, spentBefore: spentBefore)!;

        // Assert
        await Assert.That(fromSpentBefore).IsEqualTo(fromTransactions);
    }

    [Test]
    public async Task ForMonth_EarlierMonthsSpentGiven_UsesThemOverTransactions()
    {
        // Arrange, £70 of £100 known spent in January, £30 carried into February and on into March
        Budget budget = Budget(RolloverMode.CarryUnderspend, January);

        Dictionary<BudgetMonth, decimal> spentBefore = new()
        {
            [January] = 70m,
            [February] = 0m
        };

        // Act
        BudgetMonthResult result = BudgetCalculator.ForMonth(budget, [], March, TimeZoneInfo.Utc, MidMarch,
            PayCalendar.CalendarMonths, spentBefore: spentBefore)!;

        // Assert
        await Assert.That(result.CarriedIn).IsEqualTo(130m);
    }

    private static BankTransaction MovedTo(BankAccount to, decimal amount, DateTime occurredAt)
    {
        BankTransaction transaction = Import(Joint, amount, occurredAt, false, "TRANSFER", []);
        transaction.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, to.Id, DateTime.UtcNow));

        return transaction;
    }

    private static BankTransaction Split(DateTime occurredAt,
        params (decimal Amount, CustomClassification? Tag)[] parts) =>
        Split(Account, occurredAt, parts);

    private static BankTransaction Split(BankAccount account, DateTime occurredAt,
        params (decimal Amount, CustomClassification? Tag)[] parts)
    {
        BankTransaction transaction = Import(account, parts.Sum(static x => x.Amount), occurredAt, false, "PURCHASE",
            []);

        transaction.Split(parts.Select(static x => new TransactionSplit(x.Amount, x.Tag?.Id, null)).ToList(),
            parts.Select(static x => x.Tag).OfType<CustomClassification>().ToList(), transaction.UserId);

        return transaction;
    }

    private static BudgetMonthResult Calculate(Budget budget, IEnumerable<BankTransaction> transactions,
        BudgetMonth month) =>
        BudgetCalculator.ForMonth(budget, transactions, month, TimeZoneInfo.Utc, MidMarch,
            PayCalendar.CalendarMonths)!;

    private static Budget Budget(RolloverMode mode, BudgetMonth? from = null) =>
        new(UserId, "Shopping", [Shopping], [], 100m, from ?? March, mode);

    /// <summary>
    /// A card purchase, or a refund of one when <paramref name="amount"/> is money in.
    /// </summary>
    private static BankTransaction Tagged(decimal amount, DateTime occurredAt, params Guid[] tagIds) =>
        Import(Account, amount, occurredAt, false, "PURCHASE", tagIds);

    /// <summary>
    /// A card purchase on the joint account, or a refund of one when <paramref name="amount"/> is money in.
    /// </summary>
    private static BankTransaction OnJoint(decimal amount, DateTime occurredAt, params Guid[] tagIds) =>
        Import(Joint, amount, occurredAt, false, "PURCHASE", tagIds);

    private static BankTransaction Pending(decimal amount, DateTime occurredAt, params Guid[] tagIds) =>
        Import(Account, amount, occurredAt, true, "PURCHASE", tagIds);

    /// <summary>
    /// Money in the bank doesn't call a purchase, e.g. salary.
    /// </summary>
    private static BankTransaction Income(decimal amount, DateTime occurredAt, BankAccount? account = null) =>
        Import(account ?? Account, amount, occurredAt, false, "CREDIT", []);

    private static BankTransaction Import(BankAccount account, decimal amount, DateTime occurredAt, bool pending,
        string category, Guid[] tagIds)
    {
        BankTransaction transaction = BankTransaction.Import(account, new TransactionDetails(
            Guid.NewGuid().ToString(), "PURCHASE", amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            category, amount, "GBP", DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc), pending, [],
            TransactionMetadata.None, false));

        // Tagged as a rule would, which takes the tag ids as they are
        Guid ruleId = Guid.NewGuid();

        transaction.ApplyRules(new RuleOutcome(tagIds.Select(x => new RuleTag(x, ruleId)).ToList(), null),
            DateTime.UtcNow);

        return transaction;
    }
}
