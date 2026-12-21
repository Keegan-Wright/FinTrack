using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Tests.Unit.Domain.Rules;

[Category("Domain")]
public class RuleSplitTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid MemberId = Guid.NewGuid();
    private static readonly DateTime At = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
    private static readonly BankAccount Account = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");
    private static readonly CustomClassification Groceries = new(UserId, "Groceries");
    private static readonly CustomClassification Household = new(UserId, "Household");

    [Test]
    public async Task Constructor_OnePart_Throws() =>
        await Assert.That(() => Rule("One", 0, RuleAction.SplitPart(100 - 0.01m, Groceries.Id)))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_PartsNotMakingAHundred_Throws() =>
        await Assert.That(() => Rule("Short", 0, RuleAction.SplitPart(40, Groceries.Id),
                RuleAction.SplitPart(50, Household.Id)))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_TwoPartsTheSame_Throws() =>
        await Assert.That(() => Rule("Same", 0, RuleAction.SplitPart(50, Groceries.Id),
                RuleAction.SplitPart(50, Groceries.Id)))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_TwoNotes_Throws() =>
        await Assert.That(() => Rule("Notes", 0, RuleAction.AddNote("One"), RuleAction.AddNote("Two")))
            .Throws<ArgumentException>();

    [Test]
    public async Task Apply_SplitsByPercentage_TheLastPartTakingWhatsLeft()
    {
        // Arrange
        Rule rule = Rule("Thirds", 0, RuleAction.SplitPart(33.33m, Groceries.Id),
            RuleAction.SplitPart(33.33m, Household.Id), RuleAction.SplitPart(33.34m));

        BankTransaction transaction = Transaction(-10m);

        // Act
        bool changed = RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();

            await Assert.That(transaction.Splits.Select(static x => x.Amount)).IsEquivalentTo([-3.33m, -3.33m, -3.34m],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([Groceries.Id, Household.Id]);
            await Assert.That(transaction.SplitRuleId).IsEqualTo(rule.Id);
            await Assert.That(transaction.TagsSetByUser).IsFalse();
        }
    }

    [Test]
    public async Task Apply_SplitAndATag_TheSplitsTagsWin()
    {
        // Arrange
        Rule split = Rule("Split", 0, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50));
        Rule tag = Rule("Tag", 1, RuleAction.AddTag(Household));
        BankTransaction transaction = Transaction(-40m);

        // Act
        RuleEvaluator.Apply([split, tag], transaction, At);

        // Assert
        await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([Groceries.Id]);
    }

    [Test]
    public async Task Apply_RuleNoLongerSplits_PutsItBackTogether_AndTheOtherRulesTagsReturn()
    {
        // Arrange
        Rule split = Rule("Split", 0, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50));
        Rule tag = Rule("Tag", 1, RuleAction.AddTag(Household));
        BankTransaction transaction = Transaction(-40m);
        RuleEvaluator.Apply([split, tag], transaction, At);

        // Act
        split.Disable();
        bool changed = RuleEvaluator.Apply([split, tag], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.IsSplit).IsFalse();
            await Assert.That(transaction.SplitRuleId).IsNull();
            await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([Household.Id]);
        }
    }

    [Test]
    public async Task Apply_UsersOwnSplit_IsLeftAlone()
    {
        // Arrange
        Rule rule = Rule("Split", 0, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50));
        BankTransaction transaction = Transaction(-40m);

        transaction.Split([new TransactionSplit(-30m, Household.Id, null), new TransactionSplit(-10m, null, null)],
            [Household], UserId);

        // Act
        bool changed = RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(transaction.Splits[0].Amount).IsEqualTo(-30m);
            await Assert.That(transaction.SplitRuleId).IsNull();
        }
    }

    [Test]
    public async Task Apply_UserPutsARulesSplitBackTogether_TheRuleDoesntSplitItAgain()
    {
        // Arrange
        Rule rule = Rule("Split", 0, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50));
        BankTransaction transaction = Transaction(-40m);
        RuleEvaluator.Apply([rule], transaction, At);

        // Act
        transaction.Unsplit();
        bool changed = RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(transaction.IsSplit).IsFalse();
            await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([Groceries.Id]);
        }
    }

    [Test]
    public async Task Apply_Pending_WaitsUntilItSettles()
    {
        // Arrange
        Rule rule = Rule("Split", 0, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50));
        BankTransaction transaction = Transaction(-40m, pending: true);

        // Act
        RuleEvaluator.Apply([rule], transaction, At);
        bool splitWhilePending = transaction.IsSplit;
        transaction.UpdateFromSync(Details(-40m, pending: false, transaction.ExternalId));
        RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(splitWhilePending).IsFalse();
            await Assert.That(transaction.IsSplit).IsTrue();
        }
    }

    [Test]
    public async Task Apply_AmountChanges_SplitsItAgainAtTheNewAmount()
    {
        // Arrange
        Rule rule = Rule("Split", 0, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50));
        BankTransaction transaction = Transaction(-40m);
        RuleEvaluator.Apply([rule], transaction, At);

        // Act
        transaction.UpdateFromSync(Details(-50m, pending: false, transaction.ExternalId));
        RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        await Assert.That(transaction.Splits.Select(static x => x.Amount)).IsEquivalentTo([-25m, -25m]);
    }

    [Test]
    public async Task Evaluate_ForSomeoneOnMoneyIn_IsntSplit_SoALaterRulesSplitIsTaken()
    {
        // Arrange
        Rule withSam = Rule("Sam", 0, RuleAction.SplitPart(50, Groceries.Id),
            RuleAction.SplitPart(50, householdMemberId: MemberId));

        Rule plain = Rule("Plain", 1, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50));

        // Act
        RuleOutcome outcome = RuleEvaluator.Evaluate([withSam, plain], Transaction(40m));

        // Assert
        await Assert.That(outcome.Split?.RuleId).IsEqualTo(plain.Id);
    }

    [Test]
    public async Task Evaluate_AnotherPersonsRuleForSomeone_IsntSplit()
    {
        // Arrange
        Rule theirs = new(Guid.NewGuid(), "Theirs", 0, RuleMatchMode.All, [Condition()],
            [RuleAction.SplitPart(50), RuleAction.SplitPart(50, householdMemberId: MemberId)]);

        // Act
        RuleOutcome outcome = RuleEvaluator.Evaluate([theirs], Transaction(-40m));

        // Assert
        await Assert.That(outcome.Split).IsNull();
    }

    [Test]
    public async Task Apply_ForSomeone_GivesThemTheirPart()
    {
        // Arrange
        Rule rule = Rule("Sam", 0, RuleAction.SplitPart(50, Groceries.Id),
            RuleAction.SplitPart(50, householdMemberId: MemberId));

        BankTransaction transaction = Transaction(-40m);

        // Act
        RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        await Assert.That(transaction.MembersParts().Single()).IsEqualTo(new TransactionSplit(-20m, null, null,
            MemberId));
    }

    [Test]
    public async Task RemoveTag_OnAPart_LeavesThePartUntagged()
    {
        // Arrange
        Rule rule = Rule("Split", 0, RuleAction.SplitPart(50, Groceries.Id), RuleAction.SplitPart(50, Household.Id));

        // Act
        bool removed = rule.RemoveTag(Groceries.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();

            await Assert.That(rule.SplitShares()!.Select(static x => x.TagId)).IsEquivalentTo(new Guid?[] { null,
                Household.Id });

            await Assert.That(rule.IsEnabled).IsTrue();
        }
    }

    [Test]
    public async Task RemoveHouseholdMember_TheirPartBecomesTheOwners()
    {
        // Arrange
        Rule rule = Rule("Sam", 0, RuleAction.SplitPart(50, Groceries.Id),
            RuleAction.SplitPart(50, householdMemberId: MemberId));

        // Act
        bool removed = rule.RemoveHouseholdMember(MemberId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(rule.SplitShares()!.All(static x => x.HouseholdMemberId is null)).IsTrue();
        }
    }

    private static BankTransaction Transaction(decimal amount, bool pending = false) =>
        BankTransaction.Import(Account, Details(amount, pending, Guid.NewGuid().ToString()));

    private static TransactionDetails Details(decimal amount, bool pending, string externalId) =>
        new(externalId, "SUPERMARKET 123", amount < 0 ? TransactionType.Debit : TransactionType.Credit, "PURCHASE",
            amount, "GBP", At, pending, [], TransactionMetadata.None, false);

    private static RuleCondition Condition() => new(RuleField.Description, RuleOperator.Contains, "SUPERMARKET");

    private static Rule Rule(string name, int order, params RuleAction[] actions) =>
        new(UserId, name, order, RuleMatchMode.All, [Condition()], actions);
}
