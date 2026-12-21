using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Rules;

/// <summary>
/// Rules that split a transaction or give it a note, and the note the user writes.
/// </summary>
public class RuleSplitsAndNotesTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    [Before(Test)]
    public async Task SeedAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.ClassificationScenario.WithClassification("groceries", Username, "Groceries"))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("sam", Username))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", Details("GROCER STORE", -40m)))
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "main", Details("CAFE", -4m)));

    [Test]
    public async Task PreviewRuleAsync_Split_ShowsTheParts_WithWhoTheyreFor()
    {
        // Act
        RulePreview preview = await Rules().PreviewRuleAsync(null, SplitWithSam(), CancellationToken);

        // Assert
        RulePreviewChange change = preview.Changes.Single();

        using (Assert.Multiple())
        {
            await Assert.That(change.SplitChanged).IsTrue();

            await Assert.That(change.SplitAfter.Select(static x => (x.Amount, x.Tag)))
                .IsEquivalentTo([(-20m, (string?)"Groceries"), (-20m, null)]);

            await Assert.That(change.SplitAfter[1].HouseholdMember).IsNotNull();
            await Assert.That((await LoadAsync("shop")).IsSplit).IsFalse();
        }
    }

    [Test]
    public async Task ApplyRuleToExistingAsync_SplitsAndNotes_ThenUpdatingTheRuleTakesThemBack()
    {
        // Arrange
        RulesService rules = Rules();
        SaveRule rule = SplitWithSam();
        rule.Actions.Add(new RuleAction { Type = RuleActionType.AddNote, Note = " Weekly shop " });
        Rule added = await rules.AddRuleAsync(rule, CancellationToken);

        // Act
        await rules.ApplyRuleToExistingAsync(added.Id, CancellationToken);
        BankTransaction applied = await LoadAsync("shop");
        rule.Actions = [new RuleAction { Type = RuleActionType.MarkNotATransfer }];
        await rules.UpdateRuleAsync(added.Id, rule, CancellationToken);
        BankTransaction updated = await LoadAsync("shop");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(applied.MembersParts().Single().HouseholdMemberId)
                .IsEqualTo(Scenario.HouseholdMemberMappings["sam"]);

            await Assert.That(applied.Note).IsEqualTo("Weekly shop");
            await Assert.That(applied.SplitRuleId).IsEqualTo(added.Id);
            await Assert.That(updated.IsSplit).IsFalse();
            await Assert.That(updated.Note).IsNull();
            await Assert.That(updated.CustomClassificationIds).IsEmpty();
        }
    }

    [Test]
    public async Task ApplyRuleToExistingAsync_JointAccount_IsntSplitWithSomeone()
    {
        // Arrange, a joint account's spending is already shared, as when splitting by hand
        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("their-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("their-copy", "their-bank"));

        await MergeAsync("main", "their-copy");
        RulesService rules = Rules();
        Rule added = await rules.AddRuleAsync(SplitWithSam(), CancellationToken);

        // Act
        await rules.ApplyRuleToExistingAsync(added.Id, CancellationToken);

        // Assert
        await Assert.That((await LoadAsync("shop")).IsSplit).IsFalse();
    }

    [Test]
    public async Task AddRuleAsync_SplitWithSomeoneElsesHousehold_IsRefused()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("theirs", OtherUsername));

        SaveRule rule = SplitWithSam();
        rule.Actions[1].HouseholdMemberId = Scenario.HouseholdMemberMappings["theirs"];

        // Act and assert
        await Assert.ThrowsAsync<DomainRuleException>(() => Rules().AddRuleAsync(rule, CancellationToken));
    }

    [Test]
    public async Task DeleteHouseholdMemberAsync_TheirPartsInRulesBecomeTheUsers()
    {
        // Arrange
        Rule added = await Rules().AddRuleAsync(SplitWithSam(), CancellationToken);

        // Act
        await Members().DeleteHouseholdMemberAsync(Scenario.HouseholdMemberMappings["sam"], CancellationToken);

        // Assert
        Rule after = await Rules().GetRuleAsync(added.Id, CancellationToken);
        await Assert.That(after.Actions.All(static x => x.HouseholdMemberId is null)).IsTrue();
    }

    [Test]
    public async Task ChangeNoteAsync_Written_IsShown_AndFoundByTheSearch()
    {
        // Act
        Transaction changed = await Transactions().ChangeNoteAsync(Scenario.TransactionMappings["cafe"],
            new ChangeTransactionNote { Note = "  Coffee with Jo  " }, CancellationToken);

        List<Transaction> found = await Transactions()
            .GetAllTransactionsAsync(new FilterTransactions { SearchTerm = "with jo" }, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.Note).IsEqualTo("Coffee with Jo");
            await Assert.That(changed.NoteRuleName).IsNull();
            await Assert.That(found.Select(static x => x.Description)).IsEquivalentTo(["CAFE"]);
        }
    }

    [Test]
    public async Task ChangeNoteAsync_AnotherPersonsTransaction_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername));

        // Act and assert
        await Assert.ThrowsAsync<NotFoundException>(() => Transactions(OtherUsername).ChangeNoteAsync(
            Scenario.TransactionMappings["cafe"], new ChangeTransactionNote { Note = "Mine" }, CancellationToken));
    }

    [Test]
    public async Task GetAllTransactionsAsync_NoteFromARule_SaysWhichRule()
    {
        // Arrange
        RulesService rules = Rules();

        Rule added = await rules.AddRuleAsync(new SaveRule
        {
            Name = "Cafes",
            Conditions =
                [new RuleCondition { Field = RuleField.Description, Operator = RuleOperator.Contains, Value = "CAFE" }],
            Actions = [new RuleAction { Type = RuleActionType.AddNote, Note = "Treat" }]
        }, CancellationToken);

        await rules.ApplyRuleToExistingAsync(added.Id, CancellationToken);

        // Act
        Transaction cafe = (await Transactions().GetAllTransactionsAsync(new FilterTransactions(), CancellationToken)
            .ToListAsync(CancellationToken)).Single(static x => x.Description == "CAFE");

        // Assert
        await Assert.That((cafe.Note, cafe.NoteRuleName)).IsEqualTo(("Treat", "Cafes"));
    }

    /// <summary>
    /// Half of each grocery shop under Groceries, the other half Sam's.
    /// </summary>
    private SaveRule SplitWithSam() => new()
    {
        Name = "Shop with Sam",
        Conditions =
            [new RuleCondition { Field = RuleField.Description, Operator = RuleOperator.Contains, Value = "GROCER" }],
        Actions =
        [
            new RuleAction
            {
                Type = RuleActionType.SplitPart, Percent = 50,
                ClassificationId = Scenario.ClassificationMappings["groceries"]
            },
            new RuleAction
            {
                Type = RuleActionType.SplitPart, Percent = 50,
                HouseholdMemberId = Scenario.HouseholdMemberMappings["sam"]
            }
        ]
    };

    /// <summary>
    /// Merges two people's copies of the same account into a joint account, the first shown.
    /// </summary>
    private async Task MergeAsync(string shown, string hidden)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        UserLink link = new(Scenario.UserMappings[Username], Scenario.UserMappings[OtherUsername], DateTime.UtcNow);
        context.UserLinks.Add(link);

        context.JointAccounts.Add(new JointAccount(Scenario.UserMappings[Username], link.Id,
            Scenario.AccountMappings[shown], Scenario.AccountMappings[hidden], DateTime.UtcNow));

        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task<BankTransaction> LoadAsync(string name)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid id = Scenario.TransactionMappings[name];

        return await context.BankTransactions.AsNoTracking().SingleAsync(x => x.Id == id, CancellationToken);
    }

    private static TransactionDetails Details(string description, decimal amount) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description, Amount = amount, Type = TransactionType.Debit, IsPending = false,
            LabelledAsTransfer = false
        };

    private TransferMatchingService Matching(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<TransferMatchingService>.Instance,
            TimeProvider.System, TestMetrics.Unobserved);

    private RulesService Rules() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<RulesService>.Instance,
            new RuleApplicationService(CurrentUserFor(Username), DbContextFactory,
                NullLogger<RuleApplicationService>.Instance, Matching(Username),
                new AccountScope(CurrentUserFor(Username)), TimeProvider.System, TestMetrics.Unobserved),
            new AccountScope(CurrentUserFor(Username)), TimeProvider.System);

    private HouseholdMemberService Members() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<HouseholdMemberService>.Instance,
            Matching(Username),
            new AccountScope(CurrentUserFor(Username)));

    private TransactionsService Transactions(string username = Username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<TransactionsService>.Instance, TimeProvider.System,
            new AccountScope(CurrentUserFor(username)));
}
