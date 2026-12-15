using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Tests.Unit.Domain.Rules;

[Category("Domain")]
public class RuleBelongToTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid MemberId = Guid.NewGuid();
    private static readonly DateTime At = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
    private static readonly BankAccount Account = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");

    [Test]
    public async Task Constructor_TwoPeople_Throws() =>
        await Assert.That(() => Rule(UserId, RuleAction.BelongTo(MemberId), RuleAction.BelongTo(Guid.NewGuid())))
            .Throws<ArgumentException>();

    [Test]
    public async Task BelongTo_NoOne_Throws() =>
        await Assert.That(() => RuleAction.BelongTo(Guid.Empty)).Throws<ArgumentException>();

    [Test]
    public async Task Apply_OwnersRule_SaysWhoItBelongsTo()
    {
        // Arrange
        Rule rule = Rule(UserId, RuleAction.BelongTo(MemberId));
        BankTransaction transaction = Transaction();

        // Act
        bool changed = RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.BelongsToHouseholdMemberId).IsEqualTo(MemberId);
            await Assert.That(transaction.BelongingRuleId).IsEqualTo(rule.Id);
            await Assert.That(transaction.WasDecidedBy(rule.Id)).IsTrue();
        }
    }

    [Test]
    public async Task Apply_SomeoneElsesRule_LeavesItToTheOwner()
    {
        // Arrange, a rule shared by someone else names a member of their own household
        Rule theirs = Rule(Guid.NewGuid(), RuleAction.BelongTo(MemberId));
        BankTransaction transaction = Transaction();

        // Act
        RuleEvaluator.Apply([theirs], transaction, At);

        // Assert
        await Assert.That(transaction.BelongsToHouseholdMemberId).IsNull();
    }

    [Test]
    public async Task Apply_UserSaidTheHousehold_RuleLeavesIt()
    {
        // Arrange
        BankTransaction transaction = Transaction();
        transaction.BelongTo(null);

        // Act
        bool changed = RuleEvaluator.Apply([Rule(UserId, RuleAction.BelongTo(MemberId))], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(transaction.BelongsToHouseholdMemberId).IsNull();
            await Assert.That(transaction.BelongingSetByUser).IsTrue();
        }
    }

    [Test]
    public async Task Apply_RuleNoLongerSays_TakesItBack()
    {
        // Arrange
        Rule rule = Rule(UserId, RuleAction.BelongTo(MemberId));
        BankTransaction transaction = Transaction();
        RuleEvaluator.Apply([rule], transaction, At);

        // Act
        bool changed = RuleEvaluator.Apply([], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.BelongsToHouseholdMemberId).IsNull();
            await Assert.That(transaction.BelongingRuleId).IsNull();
        }
    }

    [Test]
    public async Task ForgetBelonging_AfterTheUserSaid_LetsRulesSayAgain()
    {
        // Arrange
        BankTransaction transaction = Transaction();
        transaction.BelongTo(MemberId);

        // Act
        transaction.ForgetBelonging();
        RuleEvaluator.Apply([Rule(UserId, RuleAction.BelongTo(MemberId))], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.BelongingSetByUser).IsFalse();
            await Assert.That(transaction.BelongsToHouseholdMemberId).IsEqualTo(MemberId);
        }
    }

    [Test]
    public async Task RemoveHouseholdMember_ItsOnlyAction_DisablesTheRule()
    {
        // Arrange
        Rule rule = Rule(UserId, RuleAction.BelongTo(MemberId));

        // Act
        bool removed = rule.RemoveHouseholdMember(MemberId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(rule.Actions).IsEmpty();
            await Assert.That(rule.IsEnabled).IsFalse();
        }
    }

    private static BankTransaction Transaction() =>
        BankTransaction.Import(Account, new TransactionDetails(Guid.NewGuid().ToString(), "MOBILE CO",
            TransactionType.Debit, "PURCHASE", -20m, "GBP", At, false, [], TransactionMetadata.None, false));

    private static Rule Rule(Guid userId, params RuleAction[] actions) =>
        new(userId, "Mobile", 0, RuleMatchMode.All, [
            new RuleCondition(RuleField.Description, RuleOperator.Contains, "MOBILE")
        ], actions);
}
