using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Tests.Unit.Domain.Budgeting;

/// <summary>
/// Money moved between budgets, in the month it's moved and in what rolls over after it.
/// </summary>
[Category("Domain")]
public class BudgetCalculatorMoveTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Account = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");
    private static readonly Guid Shopping = Guid.NewGuid();
    private static readonly Guid OtherBudgetId = Guid.NewGuid();
    private static readonly BudgetMonth February = new(2026, 2);
    private static readonly BudgetMonth March = new(2026, 3);
    private static readonly DateOnly MidMarch = new(2026, 3, 15);

    [Test]
    public async Task ForMonth_MovedIn_AddsToWhatsAvailable()
    {
        // Arrange, £30 over until £30 is moved in to cover it
        Budget budget = Budget(RolloverMode.None, March);
        BudgetMove move = new(UserId, March, OtherBudgetId, budget.Id, 30m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [Spent(-130m, new DateTime(2026, 3, 2))], March, [move]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Limit).IsEqualTo(100m);
            await Assert.That(result.Moved).IsEqualTo(30m);
            await Assert.That(result.Available).IsEqualTo(130m);
            await Assert.That(result.Remaining).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task ForMonth_MovedOut_TakesFromWhatsAvailable()
    {
        // Arrange
        Budget budget = Budget(RolloverMode.None, March);
        BudgetMove move = new(UserId, March, budget.Id, OtherBudgetId, 40m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [Spent(-20m, new DateTime(2026, 3, 2))], March, [move]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Moved).IsEqualTo(-40m);
            await Assert.That(result.Available).IsEqualTo(60m);
            await Assert.That(result.Remaining).IsEqualTo(40m);
        }
    }

    [Test]
    public async Task ForMonth_MovesBetweenOtherBudgets_DontCount()
    {
        // Arrange
        Budget budget = Budget(RolloverMode.None, March);
        BudgetMove move = new(UserId, March, OtherBudgetId, Guid.NewGuid(), 40m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [], March, [move]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Moved).IsEqualTo(0m);
            await Assert.That(result.Available).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task ForMonth_SeveralMoves_AddUp()
    {
        // Arrange, £50 in and £20 out
        Budget budget = Budget(RolloverMode.None, March);

        BudgetMove[] moves =
        [
            new(UserId, March, OtherBudgetId, budget.Id, 50m, null),
            new(UserId, March, budget.Id, OtherBudgetId, 20m, null)
        ];

        // Act
        BudgetMonthResult result = Calculate(budget, [], March, moves);

        // Assert
        await Assert.That(result.Moved).IsEqualTo(30m);
    }

    [Test]
    public async Task ForMonth_NoRollover_LastMonthsMovesDontCarry()
    {
        // Arrange, £30 moved in February had no effect on March
        Budget budget = Budget(RolloverMode.None, February);
        BudgetMove move = new(UserId, February, OtherBudgetId, budget.Id, 30m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [], March, [move]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.CarriedIn).IsEqualTo(0m);
            await Assert.That(result.Moved).IsEqualTo(0m);
            await Assert.That(result.Available).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task ForMonth_CarryUnderspend_CarriesWhatsLeftAfterAMoveOut()
    {
        // Arrange, £50 spent of £100 in February, then £20 of what was left moved out
        Budget budget = Budget(RolloverMode.CarryUnderspend, February);
        BudgetMove move = new(UserId, February, budget.Id, OtherBudgetId, 20m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [Spent(-50m, new DateTime(2026, 2, 10))], March, [move]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.CarriedIn).IsEqualTo(30m);
            await Assert.That(result.Available).IsEqualTo(130m);
        }
    }

    [Test]
    public async Task ForMonth_CarryUnderspend_AMoveInCarriesWhenItsUnspent()
    {
        // Arrange, £40 moved in February and none of it spent
        Budget budget = Budget(RolloverMode.CarryUnderspend, February);
        BudgetMove move = new(UserId, February, OtherBudgetId, budget.Id, 40m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [Spent(-100m, new DateTime(2026, 2, 10))], March, [move]);

        // Assert
        await Assert.That(result.CarriedIn).IsEqualTo(40m);
    }

    [Test]
    public async Task ForMonth_CarryBoth_ACoveredOverspendDoesntCarry()
    {
        // Arrange, £30 over in February, covered by a move
        Budget budget = Budget(RolloverMode.CarryBoth, February);
        BudgetMove move = new(UserId, February, OtherBudgetId, budget.Id, 30m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [Spent(-130m, new DateTime(2026, 2, 10))], March, [move]);

        // Assert
        await Assert.That(result.CarriedIn).IsEqualTo(0m);
    }

    [Test]
    public async Task ForMonth_CarryBoth_WhatsLeftOverAfterAPartCoverCarries()
    {
        // Arrange, £30 over in February, £20 of it covered
        Budget budget = Budget(RolloverMode.CarryBoth, February);
        BudgetMove move = new(UserId, February, OtherBudgetId, budget.Id, 20m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [Spent(-130m, new DateTime(2026, 2, 10))], March, [move]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.CarriedIn).IsEqualTo(-10m);
            await Assert.That(result.Available).IsEqualTo(90m);
        }
    }

    [Test]
    public async Task ForMonth_CarryBoth_AMoveOutCanCarryAnOverspend()
    {
        // Arrange, all £100 spent in February, then £25 moved out of it
        Budget budget = Budget(RolloverMode.CarryBoth, February);
        BudgetMove move = new(UserId, February, budget.Id, OtherBudgetId, 25m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [Spent(-100m, new DateTime(2026, 2, 10))], March, [move]);

        // Assert
        await Assert.That(result.CarriedIn).IsEqualTo(-25m);
    }

    [Test]
    public async Task ForMonth_MidMonth_ExpectsAStraightLineThroughWhatWasMovedToo()
    {
        // Arrange, £155 available, 15 of March's 31 days in
        Budget budget = Budget(RolloverMode.None, March);
        BudgetMove move = new(UserId, March, OtherBudgetId, budget.Id, 55m, null);

        // Act
        BudgetMonthResult result = Calculate(budget, [], March, [move]);

        // Assert
        await Assert.That(result.ExpectedByNow).IsEqualTo(75m);
    }

    private static BudgetMonthResult Calculate(Budget budget, IEnumerable<BankTransaction> transactions,
        BudgetMonth month, IEnumerable<BudgetMove> moves) =>
        BudgetCalculator.ForMonth(budget, transactions, month, TimeZoneInfo.Utc, MidMarch,
            PayCalendar.CalendarMonths, moves: moves)!;

    private static Budget Budget(RolloverMode mode, BudgetMonth from) =>
        new(UserId, "Shopping", [Shopping], [], 100m, from, mode);

    /// <summary>
    /// A card purchase tagged for the budget.
    /// </summary>
    private static BankTransaction Spent(decimal amount, DateTime occurredAt)
    {
        BankTransaction transaction = BankTransaction.Import(Account, new TransactionDetails(
            Guid.NewGuid().ToString(), "PURCHASE", TransactionType.Debit, "PURCHASE", amount, "GBP",
            DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc), false, [], TransactionMetadata.None, false));

        // Tagged as a rule would
        transaction.ApplyRules(new RuleOutcome([new RuleTag(Shopping, Guid.NewGuid())], null), DateTime.UtcNow);

        return transaction;
    }
}
