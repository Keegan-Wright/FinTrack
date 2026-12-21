using System.Text.Json;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

public class AmountCheckerTests
{
    [Test]
    [Arguments("You spent £58.82.", "£58.82")]
    [Arguments("You spent **£1,546.71**.", "£1,546.71")]
    [Arguments("You spent 58.82 in all.", "58.82")]
    [Arguments("About £59 in all.", "£59")]
    [Arguments("You're down -£58.82.", "£58.82")]
    [Arguments("Over £1,547 in all.", "£1,547")]
    public async Task Check_AmountInTheData_SaysWhere(string answer, string amount)
    {
        // Act
        List<AiAmountCheck> checks =
            Check(answer, new { moneyOut = -58.82m, groups = new[] { new { total = 1546.71m } } });

        // Assert
        await Assert.That(checks).IsEquivalentTo([new AiAmountCheck(amount, "Totals")]);
    }

    [Test]
    [Arguments("You spent £58.83.", "£58.83")]
    [Arguments("You spent £60.", "£60")]
    [Arguments("You spent £5.88.", "£5.88")]
    public async Task Check_AmountNotInTheData_HasNowhere(string answer, string amount)
    {
        // Act
        List<AiAmountCheck> checks = Check(answer, new { moneyOut = 58.82m });

        // Assert
        await Assert.That(checks).IsEquivalentTo([new AiAmountCheck(amount, null)]);
    }

    [Test]
    [Arguments("You have 2 transactions.")]
    [Arguments("That's 12.50% more.")]
    [Arguments("Since 29.11.2026.")]
    [Arguments("Up to 2026-11-29.")]
    [Arguments("Nothing at all.")]
    public async Task Check_NoAmounts_ChecksNothing(string answer)
    {
        // Act
        List<AiAmountCheck> checks = Check(answer, new { moneyOut = 58.82m });

        // Assert
        await Assert.That(checks).IsEmpty();
    }

    [Test]
    [Arguments("£12.00")]
    [Arguments("£5.50")]
    public async Task Check_SameAsACountOrPercentage_IsNotInTheData(string amount)
    {
        // Act
        List<AiAmountCheck> checks = Check($"You spent {amount}.",
            new { transactions = 12, interestRate = 5.5m, moneyOut = 58.82m });

        // Assert
        await Assert.That(checks).IsEquivalentTo([new AiAmountCheck(amount, null)]);
    }

    [Test]
    [Arguments("You spent £0.")]
    [Arguments("You spent £0.00.")]
    public async Task Check_ZeroInTheData_SaysNothing(string answer)
    {
        // Act and assert
        await Assert.That(Check(answer, new { moneyOut = 0m })).IsEmpty();
    }

    [Test]
    public async Task Check_AmountTwice_IsCheckedOnce()
    {
        // Act
        List<AiAmountCheck> checks = Check("£58.82, yes £58.82.", new { moneyOut = 58.82m });

        // Assert
        await Assert.That(checks).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Check_NothingLookedUp_FindsNoAmounts()
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        // Act
        List<AiAmountCheck> checks = AmountChecker.Check("You spent £58.82.", []);

        // Assert
        await Assert.That(checks).IsEquivalentTo([new AiAmountCheck("£58.82", null)]);
    }

    [Test]
    public async Task Check_AnotherCulture_ReadsItsAmounts()
    {
        // Arrange
        using CultureScope culture = new("de-DE");

        // Act
        List<AiAmountCheck> checks = AmountChecker.Check("Das sind 1.546,71 €.", Looked(new { moneyOut = 1546.71m }));

        // Assert
        await Assert.That(checks).IsEquivalentTo([new AiAmountCheck("1.546,71", "Totals")]);
    }

    private static List<AiAmountCheck> Check(string answer, object result)
    {
        using CultureScope culture = new("en-GB");

        return AmountChecker.Check(answer, Looked(result));
    }

    private static AIContent[] Looked(object result) =>
    [
        new FunctionCallContent("call-1", "get_totals"),
        new FunctionResultContent("call-1", JsonSerializer.SerializeToElement(result))
    ];
}
