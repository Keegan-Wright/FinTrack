using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Tests.Unit.Domain.Rules;

[Category("Domain")]
public class RuleNoteTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateTime At = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
    private static readonly BankAccount Account = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");

    [Test]
    public async Task Apply_GivesTheFirstMatchingRulesNote_AndTakesItBack()
    {
        // Arrange
        Rule later = Rule("Later", 1, "Later note");
        Rule earlier = Rule("Earlier", 0, "Weekly shop");
        BankTransaction transaction = Transaction();
        RuleEvaluator.Apply([later, earlier], transaction, At);
        string? given = transaction.Note;

        // Act
        earlier.Disable();
        later.Disable();
        RuleEvaluator.Apply([later, earlier], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(given).IsEqualTo("Weekly shop");
            await Assert.That(transaction.Note).IsNull();
            await Assert.That(transaction.NoteRuleId).IsNull();
        }
    }

    [Test]
    public async Task Apply_UsersNote_IsLeftAlone()
    {
        // Arrange
        BankTransaction transaction = Transaction();
        transaction.ChangeNote("  Birthday present  ");

        // Act
        bool changed = RuleEvaluator.Apply([Rule("Shop", 0, "Weekly shop")], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(transaction.Note).IsEqualTo("Birthday present");
        }
    }

    [Test]
    public async Task ChangeNote_Cleared_RulesDontPutItBack()
    {
        // Arrange
        Rule rule = Rule("Shop", 0, "Weekly shop");
        BankTransaction transaction = Transaction();
        RuleEvaluator.Apply([rule], transaction, At);

        // Act
        transaction.ChangeNote(" ");
        RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.Note).IsNull();
            await Assert.That(transaction.NoteSetByUser).IsTrue();
        }
    }

    [Test]
    public async Task ChangeNote_TooLong_Throws() =>
        await Assert.That(() => Transaction().ChangeNote(new string('a', BankTransaction.MaxNoteLength + 1)))
            .Throws<DomainRuleException>();

    [Test]
    public async Task WasDecidedBy_ItsNote_IsTrue()
    {
        // Arrange
        Rule rule = Rule("Shop", 0, "Weekly shop");
        BankTransaction transaction = Transaction();

        // Act
        RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        await Assert.That(transaction.WasDecidedBy(rule.Id)).IsTrue();
    }

    private static BankTransaction Transaction() =>
        BankTransaction.Import(Account, new TransactionDetails(Guid.NewGuid().ToString(), "SUPERMARKET 123",
            TransactionType.Debit, "PURCHASE", -40m, "GBP", At, false, [], TransactionMetadata.None, false));

    private static Rule Rule(string name, int order, string note) =>
        new(UserId, name, order, RuleMatchMode.All,
            [new RuleCondition(RuleField.Description, RuleOperator.Contains, "SUPERMARKET")],
            [RuleAction.AddNote(note)]);
}
