using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Classification;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Classification;

public class ClassificationServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    [Test]
    public async Task AddCustomClassificationAsync_PersistsForCurrentUserAndReturnsMapped()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        ClassificationService subject = BuildSubject();

        // Act
        Contracts.Classifications.Classification added = await subject.AddCustomClassificationAsync(
            new AddClassifications { Tag = "Groceries" }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        CustomClassification persisted = await context.CustomClassifications.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(added.Tag).IsEqualTo("Groceries");
            await Assert.That(added.ClassificationId).IsEqualTo(persisted.Id);
            await Assert.That(persisted.UserId).IsEqualTo(Scenario.UserMappings[Username]);
        }
    }

    [Test]
    [Arguments("Groceries")]
    [Arguments(" groceries ")]
    public async Task AddCustomClassificationAsync_DuplicateTagForUser_ThrowsAndAddsNothing(string tag)
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("groceries", Username, "Groceries"));

        ClassificationService subject = BuildSubject();

        // Act
        NameTakenException? exception = await Assert.ThrowsAsync<NameTakenException>(() =>
            subject.AddCustomClassificationAsync(new AddClassifications { Tag = tag }, CancellationToken));

        // Assert
        List<Contracts.Classifications.Classification> all = await subject
            .GetAllCustomClassificationsAsync(CancellationToken).ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(exception!.Name).IsEqualTo(tag.Trim());
            await Assert.That(all).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task AddCustomClassificationAsync_SameTagAsAnotherUser_IsAllowed()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("theirs", OtherUsername, "Groceries"));

        ClassificationService subject = BuildSubject();

        // Act
        Contracts.Classifications.Classification added = await subject.AddCustomClassificationAsync(
            new AddClassifications { Tag = "Groceries" }, CancellationToken);

        // Assert
        await Assert.That(added.Tag).IsEqualTo("Groceries");
    }

    [Test]
    public async Task GetAllCustomClassificationsAsync_ReturnsOnlyCurrentUsersClassifications()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("mine", Username, "Mine"))
            .Do(s => s.ClassificationScenario.WithClassification("theirs", OtherUsername, "Theirs"));

        ClassificationService subject = BuildSubject();

        // Act
        List<Contracts.Classifications.Classification> classifications = await subject
            .GetAllCustomClassificationsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(classifications.Select(x => x.Tag ?? string.Empty)).IsEquivalentTo(["Mine"]);

            await Assert.That(classifications.Single().ClassificationId)
                .IsEqualTo(Scenario.ClassificationMappings["mine"]);
        }
    }

    [Test]
    public async Task GetAllCustomClassificationsAsync_WhenUserHasNone_ReturnsEmpty()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        ClassificationService subject = BuildSubject();

        // Act
        List<Contracts.Classifications.Classification> classifications = await subject
            .GetAllCustomClassificationsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(classifications.Count).IsEqualTo(0);
    }

    [Test]
    public async Task RenameCustomClassificationAsync_WhenOwned_SavesTheNewName()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("holiday", Username, "Holiday"));

        ClassificationService subject = BuildSubject();
        Guid id = Scenario.ClassificationMappings["holiday"];

        // Act
        Contracts.Classifications.Classification renamed = await subject.RenameCustomClassificationAsync(id,
            new RenameClassification { Tag = "Travel" }, CancellationToken);

        // Assert
        GetClassification stored = await subject.GetClassificationAsync(id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(renamed.Tag).IsEqualTo("Travel");
            await Assert.That(renamed.ClassificationId).IsEqualTo(id);
            await Assert.That(stored.Tag).IsEqualTo("Travel");
        }
    }

    [Test]
    public async Task RenameCustomClassificationAsync_ToAnotherOfTheirTags_ThrowsAndKeepsTheName()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("holiday", Username, "Holiday"))
            .Do(s => s.ClassificationScenario.WithClassification("travel", Username, "Travel"));

        ClassificationService subject = BuildSubject();
        Guid id = Scenario.ClassificationMappings["holiday"];

        // Act
        await Assert.ThrowsAsync<NameTakenException>(() =>
            subject.RenameCustomClassificationAsync(id, new RenameClassification { Tag = "travel" },
                CancellationToken));

        // Assert
        await Assert.That((await subject.GetClassificationAsync(id, CancellationToken)).Tag).IsEqualTo("Holiday");
    }

    [Test]
    public async Task RenameCustomClassificationAsync_ToItsOwnNameInAnotherCase_SavesIt()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("holiday", Username, "holiday"));

        ClassificationService subject = BuildSubject();

        // Act
        Contracts.Classifications.Classification renamed = await subject.RenameCustomClassificationAsync(
            Scenario.ClassificationMappings["holiday"], new RenameClassification { Tag = "Holiday" },
            CancellationToken);

        // Assert
        await Assert.That(renamed.Tag).IsEqualTo("Holiday");
    }

    [Test]
    public async Task RenameCustomClassificationAsync_WhenOwnedByAnotherUser_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("theirs", OtherUsername));

        ClassificationService subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            subject.RenameCustomClassificationAsync(Scenario.ClassificationMappings["theirs"],
                new RenameClassification { Tag = "Mine now" }, CancellationToken));
    }

    [Test]
    public async Task GetClassificationAsync_WhenOwned_ReturnsClassification()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("bills", Username, "Bills"));

        ClassificationService subject = BuildSubject();
        Guid id = Scenario.ClassificationMappings["bills"];

        // Act
        GetClassification classification = await subject.GetClassificationAsync(id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(classification.ClassificationId).IsEqualTo(id);
            await Assert.That(classification.Tag).IsEqualTo("Bills");
        }
    }

    [Test]
    public async Task GetClassificationAsync_WhenOwnedByAnotherUser_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("theirs", OtherUsername));

        ClassificationService subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            subject.GetClassificationAsync(Scenario.ClassificationMappings["theirs"], CancellationToken));
    }

    [Test]
    public async Task AddCustomClassificationsToTransactionAsync_AppliesOwnedClassificationsOnly()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("bills", Username))
            .Do(s => s.ClassificationScenario.WithClassification("travel", Username))
            .Do(s => s.ClassificationScenario.WithClassification("theirs", OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("payment", "main"));

        ClassificationService subject = BuildSubject();

        // Act
        await subject.AddCustomClassificationsToTransactionAsync(new AddCustomClassificationsToTransaction
        {
            TransactionId = Scenario.TransactionMappings["payment"],
            Classifications =
            [
                new SelectedCustomClassification { ClassificationId = Scenario.ClassificationMappings["bills"] },
                new SelectedCustomClassification { ClassificationId = Scenario.ClassificationMappings["travel"] },
                new SelectedCustomClassification { ClassificationId = Scenario.ClassificationMappings["theirs"] }
            ]
        }, CancellationToken);

        // Assert
        BankTransaction transaction = await LoadTransactionAsync("payment");

        await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([
            Scenario.ClassificationMappings["bills"],
            Scenario.ClassificationMappings["travel"]
        ]);
    }

    [Test]
    public async Task AddCustomClassificationsToTransactionAsync_AlreadyApplied_DoesNotDuplicate()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("bills", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("payment", "main"))
            .Do(s => s.TransactionScenario.WithCustomClassification("payment", "bills"));

        ClassificationService subject = BuildSubject();

        // Act
        await subject.AddCustomClassificationsToTransactionAsync(new AddCustomClassificationsToTransaction
        {
            TransactionId = Scenario.TransactionMappings["payment"],
            Classifications =
                [new SelectedCustomClassification { ClassificationId = Scenario.ClassificationMappings["bills"] }]
        }, CancellationToken);

        // Assert
        BankTransaction transaction = await LoadTransactionAsync("payment");
        await Assert.That(transaction.CustomClassificationIds.Count).IsEqualTo(1);
    }

    [Test]
    public async Task AddCustomClassificationsToTransactionAsync_TransactionOwnedByAnotherUser_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("bills", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("other", "other-bank"))
            .Do(s => s.TransactionScenario.WithTransaction("theirs", "other"));

        ClassificationService subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => subject.AddCustomClassificationsToTransactionAsync(
            new AddCustomClassificationsToTransaction
            {
                TransactionId = Scenario.TransactionMappings["theirs"],
                Classifications =
                    [new SelectedCustomClassification { ClassificationId = Scenario.ClassificationMappings["bills"] }]
            }, CancellationToken));
    }

    [Test]
    public async Task RemoveCustomClassificationAsync_DeletesAndUnclassifiesTransactions()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("bills", Username))
            .Do(s => s.ClassificationScenario.WithClassification("travel", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("first", "main"))
            .Do(s => s.TransactionScenario.WithTransaction("second", "main"))
            .Do(s => s.TransactionScenario.WithCustomClassification("first", "bills"))
            .Do(s => s.TransactionScenario.WithCustomClassification("first", "travel"))
            .Do(s => s.TransactionScenario.WithCustomClassification("second", "bills"));

        ClassificationService subject = BuildSubject();

        // Act
        await subject.RemoveCustomClassificationAsync(Scenario.ClassificationMappings["bills"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        List<Guid> remainingClassifications = await context.CustomClassifications.Select(x => x.Id)
            .ToListAsync(CancellationToken);

        BankTransaction first = await LoadTransactionAsync("first");
        BankTransaction second = await LoadTransactionAsync("second");

        using (Assert.Multiple())
        {
            await Assert.That(remainingClassifications).IsEquivalentTo([Scenario.ClassificationMappings["travel"]]);

            await Assert.That(first.CustomClassificationIds)
                .IsEquivalentTo([Scenario.ClassificationMappings["travel"]]);

            await Assert.That(second.CustomClassificationIds.Count).IsEqualTo(0);
        }
    }

    [Test]
    public async Task RemoveCustomClassificationAsync_DropsItFromRules_DisablingAnyLeftWithNothingToDo()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("bills", Username))
            .Do(s => s.ClassificationScenario.WithClassification("travel", Username))
            .Do(s => s.RuleScenario.WithRule("billsOnly", Username, userId => TagRule(userId, "bills")))
            .Do(s => s.RuleScenario.WithRule("both", Username, userId => TagRule(userId, "bills", "travel")));

        ClassificationService subject = BuildSubject();

        // Act
        await subject.RemoveCustomClassificationAsync(Scenario.ClassificationMappings["bills"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Dictionary<Guid, Rule> rules = await context.Rules.ToDictionaryAsync(x => x.Id, CancellationToken);
        Rule billsOnly = rules[Scenario.RuleMappings["billsOnly"]];
        Rule both = rules[Scenario.RuleMappings["both"]];

        using (Assert.Multiple())
        {
            await Assert.That(billsOnly.Actions).IsEmpty();
            await Assert.That(billsOnly.IsEnabled).IsFalse();

            await Assert.That(both.Actions)
                .IsEquivalentTo([new RuleAction(RuleActionType.AddTag, Scenario.ClassificationMappings["travel"])]);

            await Assert.That(both.IsEnabled).IsTrue();
        }
    }

    [Test]
    public async Task RemoveCustomClassificationAsync_DropsItFromBudgets()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("bills", Username))
            .Do(s => s.ClassificationScenario.WithClassification("travel", Username))
            .Do(s => s.BudgetScenario.WithBudget("billsOnly", Username, userId => TagBudget(userId, "bills")))
            .Do(s => s.BudgetScenario.WithBudget("both", Username, userId => TagBudget(userId, "bills", "travel")));

        ClassificationService subject = BuildSubject();

        // Act
        await subject.RemoveCustomClassificationAsync(Scenario.ClassificationMappings["bills"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Dictionary<Guid, Budget> budgets = await context.Budgets.ToDictionaryAsync(x => x.Id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(budgets[Scenario.BudgetMappings["billsOnly"]].CoversNothing).IsTrue();

            await Assert.That(budgets[Scenario.BudgetMappings["both"]].TagIds)
                .IsEquivalentTo([Scenario.ClassificationMappings["travel"]]);
        }
    }

    [Test]
    public async Task RemoveCustomClassificationAsync_DropsItFromSavingsGoals()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("car", Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("car", Username, userId =>
            {
                SavingsGoal goal = new(userId, "Car", 0m, 0m, 1000m, null);
                goal.TrackTags([Scenario.ClassificationMappings["car"]], 0m, new DateOnly(2026, 1, 1));
                return goal;
            }));

        ClassificationService subject = BuildSubject();

        // Act
        await subject.RemoveCustomClassificationAsync(Scenario.ClassificationMappings["car"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SavingsGoal stored = await context.SavingsGoals.SingleAsync(CancellationToken);
        await Assert.That(stored.CoversNothing).IsTrue();
    }

    [Test]
    public async Task RemoveCustomClassificationAsync_OwnedByAnotherUser_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("theirs", OtherUsername));

        ClassificationService subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            subject.RemoveCustomClassificationAsync(Scenario.ClassificationMappings["theirs"], CancellationToken));
    }

    [Test]
    public async Task ChangeTagGroupAsync_WhenOwned_SavesTheGroup()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("rent", Username, "Rent"));

        ClassificationService subject = BuildSubject();
        Guid id = Scenario.ClassificationMappings["rent"];

        // Act
        Contracts.Classifications.Classification changed = await subject.ChangeTagGroupAsync(id,
            new ChangeTagGroup { Group = Contracts.Classifications.TagGroup.Need }, CancellationToken);

        // Assert
        Contracts.Classifications.Classification listed = await subject
            .GetAllCustomClassificationsAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(changed.Group).IsEqualTo(Contracts.Classifications.TagGroup.Need);
            await Assert.That(changed.Tag).IsEqualTo("Rent");
            await Assert.That(listed.Group).IsEqualTo(Contracts.Classifications.TagGroup.Need);
        }
    }

    [Test]
    public async Task ChangeTagGroupAsync_None_TakesItOutOfItsGroup()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("rent", Username, "Rent",
                Domain.Classifications.TagGroup.Need));

        ClassificationService subject = BuildSubject();

        // Act
        Contracts.Classifications.Classification changed = await subject.ChangeTagGroupAsync(
            Scenario.ClassificationMappings["rent"], new ChangeTagGroup { Group = null }, CancellationToken);

        // Assert
        await Assert.That(changed.Group).IsNull();
    }

    [Test]
    public async Task ChangeTagGroupAsync_WhenOwnedByAnotherUser_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.ClassificationScenario.WithClassification("theirs", OtherUsername));

        ClassificationService subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            subject.ChangeTagGroupAsync(Scenario.ClassificationMappings["theirs"],
                new ChangeTagGroup { Group = Contracts.Classifications.TagGroup.Want }, CancellationToken));
    }

    [Test]
    public async Task GetTagGroupSplitAsync_NeverChanged_Is50To30To20()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));

        // Act
        Contracts.Classifications.TagGroupSplit split = await BuildSubject().GetTagGroupSplitAsync(CancellationToken);

        // Assert
        await Assert.That((split.Needs, split.Wants, split.Savings)).IsEqualTo((50, 30, 20));
    }

    [Test]
    public async Task ChangeTagGroupSplitAsync_SavesIt_AndChangesTheSameOneAfter()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername));

        ClassificationService subject = BuildSubject();

        // Act
        await subject.ChangeTagGroupSplitAsync(
            new Contracts.Classifications.TagGroupSplit { Needs = 60, Wants = 30, Savings = 10 }, CancellationToken);

        Contracts.Classifications.TagGroupSplit changed = await subject.ChangeTagGroupSplitAsync(
            new Contracts.Classifications.TagGroupSplit { Needs = 40, Wants = 30, Savings = 30 }, CancellationToken);

        // Assert, one each, and only theirs
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Contracts.Classifications.TagGroupSplit stored = await subject.GetTagGroupSplitAsync(CancellationToken);

        Contracts.Classifications.TagGroupSplit others = await new ClassificationService(
                CurrentUserFor(OtherUsername), DbContextFactory, NullLogger<ClassificationService>.Instance,
                new AccountScope(CurrentUserFor(OtherUsername)), TimeProvider.System)
            .GetTagGroupSplitAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That((changed.Needs, changed.Wants, changed.Savings)).IsEqualTo((40, 30, 30));
            await Assert.That((stored.Needs, stored.Wants, stored.Savings)).IsEqualTo((40, 30, 30));
            await Assert.That(await context.TagGroupSplits.CountAsync(CancellationToken)).IsEqualTo(1);
            await Assert.That((others.Needs, others.Wants, others.Savings)).IsEqualTo((50, 30, 20));
        }
    }

    private async Task<BankTransaction> LoadTransactionAsync(string transactionName)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid id = Scenario.TransactionMappings[transactionName];

        return await context.BankTransactions.SingleAsync(x => x.Id == id, CancellationToken);
    }

    private ClassificationService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<ClassificationService>.Instance,
            new AccountScope(CurrentUserFor(Username)), TimeProvider.System);

    private Rule TagRule(Guid userId, params string[] tagNames) =>
        new(userId, "Tags", 0, RuleMatchMode.All,
            [new RuleCondition(RuleField.Description, RuleOperator.Contains, "BILL")],
            tagNames.Select(x => new RuleAction(RuleActionType.AddTag, Scenario.ClassificationMappings[x])));

    private Budget TagBudget(Guid userId, params string[] tagNames) =>
        new(userId, "Budget", tagNames.Select(x => Scenario.ClassificationMappings[x]), [], 100m,
            new BudgetMonth(2026, 1), RolloverMode.None);
}
