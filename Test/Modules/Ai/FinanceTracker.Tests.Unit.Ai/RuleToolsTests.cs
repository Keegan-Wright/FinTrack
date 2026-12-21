using System.Text.Json;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class RuleToolsTests : AiToolTestBase
{
    private static readonly AccountInfo Current = Account("Current", "Example Bank");
    private static readonly Guid Groceries = Guid.NewGuid();

    private readonly IRulesService _rulesService = Substitute.For<IRulesService>();

    public RuleToolsTests()
    {
        IClassificationService tags = Substitute.For<IClassificationService>();

        tags.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[]
                {
                    new Classification { ClassificationId = Groceries, Tag = "Groceries" },
                    new Classification { ClassificationId = Guid.NewGuid(), Tag = "Holiday", SharedBy = "Jane Doe" }
                }
                .ToAsyncEnumerable());

        IBillsService bills = Substitute.For<IBillsService>();
        bills.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Bill>());
        IDebtsService debts = Substitute.For<IDebtsService>();
        debts.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Debt>());
        HasAccounts(Current);
        Services.AddSingleton(_rulesService);
        Services.AddSingleton(tags);
        Services.AddSingleton(bills);
        Services.AddSingleton(debts);
    }

    [Test]
    public async Task GetRules_PutsEachInWords()
    {
        // Arrange
        Has(new Rule
        {
            Name = "Food shop",
            IsEnabled = true,
            MatchMode = RuleMatchMode.All,
            Conditions =
            [
                Condition(RuleField.Counterparty, RuleOperator.Contains, "grocer"),
                Condition(RuleField.Amount, RuleOperator.Between, "5.00", "50.50"),
                Condition(RuleField.Type, RuleOperator.Equals, "Debit"),
                Condition(RuleField.Account, RuleOperator.Equals, Current.Id.ToString())
            ],
            Actions =
            [
                new RuleAction { Type = RuleActionType.AddTag, ClassificationId = Groceries },
                new RuleAction { Type = RuleActionType.MarkNotATransfer }
            ]
        });

        // Act
        JsonElement rule = (await CallAsync("get_rules")).GetProperty("rules")[0];

        // Assert
        JsonElement conditions = rule.GetProperty("conditions");

        using (Assert.Multiple())
        {
            await Assert.That(rule.GetProperty("position").GetInt32()).IsEqualTo(1);
            await Assert.That(rule.GetProperty("isOn").GetBoolean()).IsTrue();
            await Assert.That(conditions[0].GetProperty("field").GetString()).IsEqualTo("Merchant or payee");
            await Assert.That(conditions[0].GetProperty("value").GetString()).IsEqualTo("grocer");
            await Assert.That(conditions[1].GetProperty("amount").GetDecimal()).IsEqualTo(5m);
            await Assert.That(conditions[1].GetProperty("upToAmount").GetDecimal()).IsEqualTo(50.5m);
            await Assert.That(conditions[2].GetProperty("value").GetString()).IsEqualTo("money out");
            await Assert.That(conditions[3].GetProperty("value").GetString()).IsEqualTo("Current (Example Bank)");

            await Assert.That(string.Join(",", rule.GetProperty("actions").EnumerateArray()
                    .Select(static x => x.GetString())))
                .IsEqualTo("Adds the tag Groceries,Marks it as not a transfer");
        }
    }

    [Test]
    public async Task GetRules_PointingAtWhatWasRemoved_SaysSo()
    {
        // Arrange
        Has(new Rule
        {
            Name = "Old",
            Conditions = [Condition(RuleField.Account, RuleOperator.Equals, Guid.NewGuid().ToString())],
            Actions = [new RuleAction { Type = RuleActionType.PayBill, BillId = Guid.NewGuid() }]
        });

        // Act
        JsonElement rule = (await CallAsync("get_rules")).GetProperty("rules")[0];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(rule.GetProperty("conditions")[0].GetProperty("value").GetString())
                .IsEqualTo("a removed account");

            await Assert.That(rule.GetProperty("actions")[0].GetString()).IsEqualTo("Pays the bill that was deleted");
        }
    }

    [Test]
    public async Task GetRules_SharedByAnotherPerson_UsesItsOwnNamesAndHasNoPosition()
    {
        // Arrange
        Guid tag = Guid.NewGuid();

        Has(new Rule
        {
            Name = "Theirs",
            SharedBy = "Jane Doe",
            Names = { [tag] = "Their tag" },
            Actions = [new RuleAction { Type = RuleActionType.AddTag, ClassificationId = tag }]
        });

        // Act
        JsonElement rule = (await CallAsync("get_rules")).GetProperty("rules")[0];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(rule.TryGetProperty("position", out _)).IsFalse();
            await Assert.That(rule.GetProperty("sharedBy").GetString()).IsEqualTo("Jane Doe");
            await Assert.That(rule.GetProperty("actions")[0].GetString()).IsEqualTo("Adds the tag Their tag");
        }
    }

    [Test]
    public async Task GetRules_None_SaysSo()
    {
        // Arrange
        Has();

        // Act
        JsonElement rules = await CallAsync("get_rules");

        // Assert
        await Assert.That(rules.GetProperty("note").GetString()).Contains("no rules in FinTrack");
    }

    [Test]
    public async Task DraftRule_FromPlainWords_LinksToTheEditorWithItFilledIn_AndSavesNothing()
    {
        // Arrange
        _rulesService.PreviewRuleAsync(null, Arg.Any<SaveRule>(), Arg.Any<CancellationToken>()).Returns(new RulePreview
        {
            Changed = 3,
            Changes =
            [
                new RulePreviewChange { Description = "CORNER SHOP 123", Amount = -4.5m, TransactionTime = Now }
            ]
        });

        // Act
        JsonElement drafted = await CallAsync("draft_rule", new
        {
            conditions = new[] { new { field = "Counterparty", @operator = "Contains", value = "corner shop" } },
            addTags = new[] { "groceries" }
        });

        // Assert
        string link = drafted.GetProperty("link").GetString()!;
        SaveRule? inLink = RuleDraftLink.Read(link[(link.IndexOf('=') + 1)..]);

        using (Assert.Multiple())
        {
            await Assert.That(link).StartsWith("/Rules/new?draft=");
            await Assert.That(inLink!.Name).IsEqualTo("corner shop");
            await Assert.That(inLink.Conditions.Single().Value).IsEqualTo("corner shop");
            await Assert.That(inLink.Actions.Single().ClassificationId).IsEqualTo(Groceries);
            await Assert.That(drafted.GetProperty("wouldChange").GetInt32()).IsEqualTo(3);

            await Assert.That(drafted.GetProperty("examples")[0].GetProperty("description").GetString())
                .IsEqualTo("CORNER SHOP 123");

            await Assert.That(drafted.GetProperty("rule").GetProperty("actions")[0].GetString())
                .IsEqualTo("Adds the tag Groceries");

            await Assert.That(drafted.GetProperty("openLabel").GetString()).IsEqualTo("Check and save the rule");
            await Assert.That(drafted.GetProperty("note").GetString()).StartsWith("Nothing is saved");

            await Assert.That(_rulesService.ReceivedCalls().Select(static x => x.GetMethodInfo().Name))
                .IsEquivalentTo(["PreviewRuleAsync"]);
        }
    }

    [Test]
    public async Task DraftRule_AccountByNameAndMoneyOut_GivesTheAccountsIdAndDebit()
    {
        // Arrange
        HasNoPreview();

        // Act
        JsonElement drafted = await CallAsync("draft_rule", new
        {
            conditions = new[]
            {
                new { field = "Account", @operator = "Equals", value = "current" },
                new { field = "Type", @operator = "Equals", value = "money out" }
            },
            transfer = true,
            name = "Out of current"
        });

        // Assert
        string link = drafted.GetProperty("link").GetString()!;
        SaveRule inLink = RuleDraftLink.Read(link[(link.IndexOf('=') + 1)..])!;

        using (Assert.Multiple())
        {
            await Assert.That(inLink.Name).IsEqualTo("Out of current");
            await Assert.That(inLink.Conditions[0].Value).IsEqualTo(Current.Id.ToString());
            await Assert.That(inLink.Conditions[1].Value).IsEqualTo("Debit");
            await Assert.That(inLink.Actions.Single().Type).IsEqualTo(RuleActionType.MarkAsTransfer);
        }
    }

    [Test]
    [Arguments("Takeaways")]
    [Arguments("Holiday")]
    public async Task DraftRule_TagThatIsntTheirOwn_RefusesWithTheirTags(string tag)
    {
        // Arrange
        HasNoPreview();

        // Act
        JsonElement refused = await CallAsync("draft_rule", new
        {
            conditions = new[] { new { field = "Counterparty", @operator = "Contains", value = "shop" } },
            addTags = new[] { tag }
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(refused.GetProperty("problem").GetString()).Contains(tag);

            await Assert.That(refused.GetProperty("names").EnumerateArray().Select(static x => x.GetString()
                ?? string.Empty))
                .IsEquivalentTo(["Groceries"]);

            await _rulesService.DidNotReceive()
                .PreviewRuleAsync(Arg.Any<Guid?>(), Arg.Any<SaveRule>(), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task DraftRule_NothingForItToDo_RefusesSayingWhy()
    {
        // Arrange
        HasNoPreview();

        // Act
        JsonElement refused = await CallAsync("draft_rule", new
        {
            conditions = new[] { new { field = "Amount", @operator = "Contains", value = "ten" } }
        });

        // Assert
        string problem = refused.GetProperty("problem").GetString()!;

        using (Assert.Multiple())
        {
            await Assert.That(problem).Contains("Add at least one action");
            await Assert.That(problem).Contains("Contains can't be used on Amount");
        }
    }

    private void HasNoPreview() =>
        _rulesService.PreviewRuleAsync(null, Arg.Any<SaveRule>(), Arg.Any<CancellationToken>())
            .Returns(new RulePreview());

    private void Has(params Rule[] rules) =>
        _rulesService.GetRulesAsync(Arg.Any<CancellationToken>()).Returns(_ => rules.ToAsyncEnumerable());

    private static RuleCondition Condition(RuleField field, RuleOperator comparison, string value,
        string? second = null) =>
        new() { Field = field, Operator = comparison, Value = value, SecondValue = second };
}
