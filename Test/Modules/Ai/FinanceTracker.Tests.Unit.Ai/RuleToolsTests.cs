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
            .Returns(_ => new[] { new Classification { ClassificationId = Groceries, Tag = "Groceries" } }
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

    private void Has(params Rule[] rules) =>
        _rulesService.GetRulesAsync(Arg.Any<CancellationToken>()).Returns(_ => rules.ToAsyncEnumerable());

    private static RuleCondition Condition(RuleField field, RuleOperator comparison, string value,
        string? second = null) =>
        new() { Field = field, Operator = comparison, Value = value, SecondValue = second };
}
