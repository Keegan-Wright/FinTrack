using FinanceTracker.Client.Components.Budgets;
using FinanceTracker.Contracts.Budgets;

namespace FinanceTracker.Tests.Unit.Client.Budgets;

public class BudgetTextTests
{
    [Test]
    [Arguments(null, false, null)]
    [Arguments(null, true, "Household")]
    [Arguments("Sam Taylor", true, "Household · Sam Taylor's")]
    public async Task SharedText_SaysItsAHouseholdBudgetAndWhose(string? sharedBy, bool household, string? expected) =>
        await Assert.That(BudgetText.SharedText(new BudgetStatus
        {
            BudgetId = Guid.NewGuid(), Name = "Groceries", SharedBy = sharedBy, IsHousehold = household
        })).IsEqualTo(expected);

    [Test]
    [Arguments(true, false, "Groceries")]
    [Arguments(false, true, "All spending on Joint")]
    [Arguments(true, true, "Groceries on Joint")]
    [Arguments(false, false, null)]
    public async Task Covers_NamesItsTagsAndAccounts(bool withTag, bool withAccount, string? expected)
    {
        // Arrange
        Guid groceries = Guid.NewGuid();
        Guid joint = Guid.NewGuid();
        Budget budget = new()
        {
            Id = Guid.NewGuid(),
            Name = "Budget",
            TagIds = withTag ? [groceries] : [],
            AccountIds = withAccount ? [joint] : [],
            AccountNames = new Dictionary<Guid, string> { [joint] = "Joint" }
        };

        // Act
        string? covers = BudgetText.Covers(budget, new Dictionary<Guid, string> { [groceries] = "Groceries" });

        // Assert
        await Assert.That(covers).IsEqualTo(expected);
    }

    [Test]
    public async Task Covers_AnAccountCountingMoneyMovedOut_SaysSo()
    {
        // Arrange
        Guid joint = Guid.NewGuid();
        Budget budget = new()
        {
            Id = Guid.NewGuid(), Name = "Joint account", AccountIds = [joint], CountsTransfersOut = true,
            AccountNames = new Dictionary<Guid, string> { [joint] = "Joint" }
        };

        // Act
        string? covers = BudgetText.Covers(budget, new Dictionary<Guid, string>());

        // Assert
        await Assert.That(covers).IsEqualTo("All spending and money moved out of Joint");
    }

    [Test]
    public async Task Covers_SeveralPrivateAccounts_SaysSoOnce()
    {
        // Arrange
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Budget budget = new()
        {
            Id = Guid.NewGuid(), Name = "Food", SharedBy = "Sam Taylor", AccountIds = [first, second],
            AccountNames = new Dictionary<Guid, string>
            {
                [first] = "A private account", [second] = "A private account"
            }
        };

        // Act
        string? covers = BudgetText.Covers(budget, new Dictionary<Guid, string>());

        // Assert
        await Assert.That(covers).IsEqualTo("All spending on A private account");
    }

    [Test]
    public async Task Covers_SomeoneElsesBudget_UsesItsOwnTagNames()
    {
        // Arrange
        Guid theirs = Guid.NewGuid();
        Budget budget = new()
        {
            Id = Guid.NewGuid(), Name = "Food", SharedBy = "Sam Taylor", TagIds = [theirs],
            TagNames = new Dictionary<Guid, string> { [theirs] = "Food shop" }
        };

        // Act
        string? covers = BudgetText.Covers(budget, new Dictionary<Guid, string>());

        // Assert
        await Assert.That(covers).IsEqualTo("Food shop");
    }

    [Test]
    [Arguments(120, 400, "£120.00 of £400.00", "£280.00 left")]
    [Arguments(430, 400, "£430.00 of £400.00", "£30.00 over")]
    public async Task SpentAndRemaining_SayWhereItStands(int spent, int available, string spentOf, string remaining)
    {
        // Arrange
        using CultureScope culture = new();
        BudgetStatus status = Status(spent, available);

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(BudgetText.SpentOf(status)).IsEqualTo(spentOf);
            await Assert.That(BudgetText.Remaining(status)).IsEqualTo(remaining);
        }
    }

    [Test]
    [Arguments(100, 120, "On pace")]
    [Arguments(160, 120, "£40.00 ahead of pace")]
    public async Task Pace_ComparesWithASteadyPace(int spent, int expected, string text)
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        await Assert.That(BudgetText.Pace(Status(spent, 400, expected))).IsEqualTo(text);
    }

    [Test]
    public async Task GoingOver_SaysWhatItsOnPaceFor()
    {
        // Arrange
        using CultureScope culture = new();
        BudgetStatus status = new() { Name = "Groceries", OnPaceFor = 455m, GoingOver = true };

        // Act & Assert
        await Assert.That(BudgetText.GoingOver(status)).IsEqualTo("On pace for £455.00");
    }

    [Test]
    public async Task GoingOver_NotGoingOver_IsNull() =>
        await Assert.That(BudgetText.GoingOver(new BudgetStatus { Name = "Groceries", OnPaceFor = 380m })).IsNull();

    [Test]
    [Arguments(50, "Includes £50.00 carried over")]
    [Arguments(-30, "£30.00 less for last month's overspend")]
    [Arguments(0, null)]
    public async Task CarriedIn_SaysWhatCameFromLastMonth(int carriedIn, string? text)
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        await Assert.That(BudgetText.CarriedIn(Status(0, 400, carriedIn: carriedIn))).IsEqualTo(text);
    }

    [Test]
    [Arguments(100, 400, 0.25)]
    [Arguments(500, 400, 1.0)]
    [Arguments(-20, 400, 0.0)]
    [Arguments(10, 0, 1.0)]
    [Arguments(0, 0, 0.0)]
    public async Task Progress_IsHowMuchIsUsedUp(int spent, int available, double progress) =>
        await Assert.That(BudgetText.Progress(Status(spent, available))).IsEqualTo(progress);

    private static BudgetStatus Status(decimal spent, decimal available, decimal expected = 0, decimal carriedIn = 0) =>
        new()
        {
            Name = "Groceries",
            Limit = available - carriedIn,
            CarriedIn = carriedIn,
            Available = available,
            Spent = spent,
            Remaining = available - spent,
            ExpectedByNow = expected,
            OnPace = spent <= expected
        };

    [Test]
    [Arguments(30, "Includes £30.00 moved in")]
    [Arguments(-30, "£30.00 moved out")]
    public async Task Moved_SaysWhichWay(int moved, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        await Assert.That(BudgetText.Moved(new BudgetStatus { Name = "Groceries", Moved = moved }))
            .IsEqualTo(expected);
    }

    [Test]
    public async Task Moved_NothingMoved_SaysNothing() =>
        await Assert.That(BudgetText.Moved(new BudgetStatus { Name = "Groceries" })).IsNull();

    [Test]
    public async Task MoveDetail_SaysWhenWhyAndWho()
    {
        // Arrange
        using CultureScope culture = new();
        BudgetMove move = new()
        {
            FromBudgetName = "Fun",
            ToBudgetName = "Groceries",
            Amount = 30m,
            Note = "Food shop ran over",
            MovedAt = new DateTime(2026, 3, 3, 12, 0, 0, DateTimeKind.Utc),
            MovedBy = "Jane Doe"
        };

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(BudgetText.MoveTitle(move)).IsEqualTo("Fun to Groceries");
            await Assert.That(BudgetText.MoveDetail(move)).IsEqualTo("3 Mar · Food shop ran over · by Jane Doe");
        }
    }
}
