using FinanceTracker.Contracts.Rules;

namespace FinanceTracker.Tests.Unit.Client.Rules;

public class RuleDraftLinkTests
{
    [Test]
    public async Task Write_ThenRead_GivesTheRuleBack()
    {
        // Arrange
        SaveRule rule = new()
        {
            Name = "Corner shop & café",
            MatchMode = RuleMatchMode.Any,
            Conditions = [new RuleCondition { Field = RuleField.Amount, Operator = RuleOperator.Between, Value = "5",
                SecondValue = "10.50" }],
            Actions = [new RuleAction { Type = RuleActionType.AddNote, Note = "Snacks?" }]
        };

        // Act
        string written = RuleDraftLink.Write(rule);
        SaveRule? read = RuleDraftLink.Read(written);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(written).Matches("^[A-Za-z0-9_-]+$");
            await Assert.That(read!.Name).IsEqualTo(rule.Name);
            await Assert.That(read.MatchMode).IsEqualTo(RuleMatchMode.Any);
            await Assert.That(read.Conditions.Single().SecondValue).IsEqualTo("10.50");
            await Assert.That(read.Actions.Single().Note).IsEqualTo("Snacks?");
        }
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("not base64!")]
    [Arguments("bm90IGpzb24")]
    public async Task Read_SomethingThatIsntARule_GivesNull(string? value)
    {
        // Act
        SaveRule? read = RuleDraftLink.Read(value);

        // Assert
        await Assert.That(read).IsNull();
    }

    [Test]
    [Arguments("""{"name":"A","conditions":null,"actions":[]}""")]
    [Arguments("""{"name":"A","conditions":[null],"actions":[]}""")]
    [Arguments("""{"name":"A","conditions":[],"actions":[null]}""")]
    [Arguments("""{"name":null,"conditions":[],"actions":[]}""")]
    public async Task Read_RuleWithPartsMissing_GivesNull(string json)
    {
        // Arrange
        string value = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(json));

        // Act
        SaveRule? read = RuleDraftLink.Read(value);

        // Assert
        await Assert.That(read).IsNull();
    }

    [Test]
    public async Task Read_TooLong_GivesNull()
    {
        // Arrange
        SaveRule rule = new() { Name = new string('a', RuleDraftLink.MostCharacters) };

        // Act
        SaveRule? read = RuleDraftLink.Read(RuleDraftLink.Write(rule));

        // Assert
        await Assert.That(read).IsNull();
    }
}
