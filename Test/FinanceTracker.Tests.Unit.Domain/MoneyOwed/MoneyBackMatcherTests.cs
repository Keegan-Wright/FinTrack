using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Tests.Unit.Domain.MoneyOwed;

[Category("Domain")]
public class MoneyBackMatcherTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Current = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Current", "GBP");
    private static readonly BankAccount Savings = new(UserId, Guid.NewGuid(), "acc-2", "SAVINGS", "Saver", "GBP");
    private static readonly DateTime Paid = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task Match_MoneyInCloseToTheAmountAfterThePayment_BringsItBack()
    {
        // Arrange
        ExpectedMoney expected = Expect(30m);
        BankTransaction back = Transaction("SAM SMITH", 29.50m, Paid.AddDays(3), Savings);

        // Act
        IReadOnlyList<MoneyBack> found = Match([expected], [back]);

        // Assert
        await Assert.That(found).IsEquivalentTo([new MoneyBack(expected, back)]);
    }

    [Test]
    [Arguments(25, 3)]
    [Arguments(30, -1)]
    [Arguments(-30, 3)]
    public async Task Match_TooFarOffBeforeThePaymentOrMoneyOut_IsNone(decimal amount, int days)
    {
        // Act
        IReadOnlyList<MoneyBack> found = Match([Expect(30m)], [Transaction("SAM", amount, Paid.AddDays(days))]);

        // Assert
        await Assert.That(found).IsEmpty();
    }

    [Test]
    public async Task Match_MovedFromAnotherOfYourAccounts_IsNone()
    {
        // Arrange
        BankTransaction moved = Transaction("FROM SAVER", 30m, Paid.AddDays(2));
        moved.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, Savings.Id, Paid));

        // Act
        IReadOnlyList<MoneyBack> found = Match([Expect(30m)], [moved]);

        // Assert
        await Assert.That(found).IsEmpty();
    }

    [Test]
    public async Task Match_AlreadyUsedOrAlreadyBack_IsNone()
    {
        // Arrange
        BankTransaction used = Transaction("SAM", 30m, Paid.AddDays(2));
        ExpectedMoney back = Expect(30m);
        back.TickedOff(DateOnly.FromDateTime(Paid));

        // Act
        IReadOnlyList<MoneyBack> found = MoneyBackMatcher.Match([Expect(30m), back],
            [used], new HashSet<Guid> { used.Id }, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(found).IsEmpty();
    }

    [Test]
    public async Task Match_TwoWaitingForTheSameAmount_EachTakesOneMoneyIn()
    {
        // Arrange
        ExpectedMoney first = Expect(30m, paidDaysEarlier: 2);
        ExpectedMoney second = Expect(30m);
        BankTransaction one = Transaction("SAM", 30m, Paid.AddDays(1));
        BankTransaction two = Transaction("ALEX", 30m, Paid.AddDays(2));

        // Act
        IReadOnlyList<MoneyBack> found = Match([second, first], [two, one]);

        // Assert
        await Assert.That(found).IsEquivalentTo([new MoneyBack(first, one), new MoneyBack(second, two)]);
    }

    [Test]
    public async Task Match_WhoFromInADescription_IsPreferred()
    {
        // Arrange
        ExpectedMoney expected = Expect(30m, from: "Alex");
        BankTransaction sam = Transaction("SAM SMITH", 30m, Paid.AddDays(1));
        BankTransaction alex = Transaction("ALEX JONES", 29.90m, Paid.AddDays(2));

        // Act
        IReadOnlyList<MoneyBack> found = Match([expected], [sam, alex]);

        // Assert
        await Assert.That(found.Single().MoneyIn).IsSameReferenceAs(alex);
    }

    [Test]
    public async Task ChoicesFor_MoneyInSinceThePayment_NamedThenClosestThenEarliest()
    {
        // Arrange
        ExpectedMoney expected = Expect(30m, "Sam");
        BankTransaction far = Transaction("EMPLOYER", 2000m, Paid.AddDays(1));
        BankTransaction close = Transaction("ALEX", 29m, Paid.AddDays(3));
        BankTransaction closeEarlier = Transaction("JO", 31m, Paid.AddDays(2));
        BankTransaction named = Transaction("SAM SMITH", 10m, Paid.AddDays(4), Savings);

        // Act
        IReadOnlyList<ITransactionFacts> choices = MoneyBackMatcher.ChoicesFor(expected,
            [far, close, closeEarlier, named], new HashSet<Guid>(), TimeZoneInfo.Utc);

        // Assert
        await Assert.That(choices.Select(static x => x.Id)).IsEquivalentTo(
            [named.Id, closeEarlier.Id, close.Id, far.Id],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task ChoicesFor_BeforeThePaymentMoneyOutMovedOrUsed_AreLeftOut()
    {
        // Arrange
        BankTransaction before = Transaction("SAM", 30m, Paid.AddDays(-1));
        BankTransaction moneyOut = Transaction("SHOP", -30m, Paid.AddDays(1));
        BankTransaction moved = Transaction("FROM SAVER", 30m, Paid.AddDays(2));
        moved.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, Savings.Id, Paid));
        BankTransaction used = Transaction("ALEX", 30m, Paid.AddDays(2));

        // Act
        IReadOnlyList<ITransactionFacts> choices = MoneyBackMatcher.ChoicesFor(Expect(30m),
            [before, moneyOut, moved, used], new HashSet<Guid> { used.Id }, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(choices).IsEmpty();
    }

    private static IReadOnlyList<MoneyBack> Match(IEnumerable<ExpectedMoney> expected,
        IEnumerable<ITransactionFacts> moneyIn) =>
        MoneyBackMatcher.Match(expected, moneyIn, new HashSet<Guid>(), TimeZoneInfo.Utc);

    private static ExpectedMoney Expect(decimal amount, string? from = null, int paidDaysEarlier = 0)
    {
        DateTime paid = Paid.AddDays(-paidDaysEarlier);
        BankTransaction payment = Transaction("CONCERT TICKETS", -60m, paid);
        DateOnly paidOn = DateOnly.FromDateTime(paid);

        return new ExpectedMoney(UserId, payment, paidOn, amount, from, paidOn.AddDays(14));
    }

    private static BankTransaction Transaction(string description, decimal amount, DateTime at,
        BankAccount? account = null) =>
        BankTransaction.Import(account ?? Current, new TransactionDetails(Guid.NewGuid().ToString(), description,
            amount < 0 ? TransactionType.Debit : TransactionType.Credit, "TRANSFER", amount, "GBP", at, false, [],
            TransactionMetadata.None, false));
}
