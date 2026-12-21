using System.Text.Json;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.AI;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Ai;

public class SourceFinderTests
{
    [Test]
    [Arguments("get_totals", """{"tags":["Eating out"]}""", "Eating out, all dates")]
    [Arguments("get_totals", """{"from":"2026-11-01","to":"2026-11-29"}""", "1 Nov 2026 to 29 Nov 2026")]
    [Arguments("get_totals", """{"to":"2026-11-29"}""", "everything up to 29 Nov 2026")]
    [Arguments("get_totals", """{"from":"2026-11-01","tags":null}""", "from 1 Nov 2026")]
    [Arguments("get_totals", """{"from":"last month"}""", "from last month")]
    [Arguments("get_spending_breakdown", """{"by":"Tag"}""", "by tag, all dates")]
    [Arguments("search_transactions", """{"text":"steam","limit":5}""", "\"steam\", all dates")]
    [Arguments("get_totals", """{"accountIds":["8f0c5cf2-4f3e-4b7a-9f51-0d9a0f3b2a11"]}""", "1 account, all dates")]
    [Arguments("compare_periods",
        """{"firstFrom":"2025-01-01","firstTo":"2025-12-31","secondFrom":"2026-01-01","secondTo":"2026-11-29"}""",
        "1 Jan 2025 to 31 Dec 2025 against 1 Jan 2026 to 29 Nov 2026")]
    [Arguments("get_totals", """{"by":"Tag"}""", "all dates")]
    [Arguments("get_spending_breakdown", """{"by":"Tag","tags":["Groceries"]}""", "by tag, all dates")]
    [Arguments("get_bills", """{"year":2026,"month":11}""", "month 11 of 2026")]
    [Arguments("get_upcoming_payments", """{"days":14}""", "next 14 days")]
    [Arguments("get_debts", "{}", null)]
    [Arguments("get_debts", """{"name":"Car loan"}""", "Car loan")]
    [Arguments("get_totals", """{"text":"City Rail","banks":["Example Bank"]}""",
        "\"City Rail\", Example Bank, all dates")]
    [Arguments("search_transactions", """{"direction":"Out","minAmount":50}""", "money out, 50 or more, all dates")]
    [Arguments("get_balance_history", "{}", "last 12 months")]
    [Arguments("get_balance_history", """{"from":"2026-05-03","to":"2026-05-03"}""", "3 May 2026")]
    [Arguments("get_days", """{"from":"2026-05-03","kinds":["Event"]}""", "event, 3 May 2026")]
    [Arguments("get_days", """{"from":"2026-05-03","to":"2026-05-09"}""", "3 May 2026 to 9 May 2026")]
    [Arguments("get_regular_payments", """{"banks":["Example Bank"]}""", "Example Bank")]
    public async Task Find_SaysWhatTheCallAskedFor(string tool, string arguments, string? expected)
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        // Act
        AiSource? source = Find(tool, arguments, """{"link":"/Reports"}""");

        // Assert
        await Assert.That(source!.Details).IsEqualTo(expected);
    }

    [Test]
    public async Task Find_PutsTheDataInWords()
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        // Act
        AiSource? source = Find("get_totals", "{}", """
            {"from":"2026-11-01","moneyOut":1546.71,"transactions":1200,"interestRate":5.5,"tags":["Eating out","Takeaways"],
             "moreThanShown":false,"first":{"moneyIn":5},"link":"/Reports","note":"For the model",
             "groups":[{"id":"1","name":"Groceries","moneyOut":300},{"name":"Takeaways","moneyOut":4.5,"pending":true}]}
            """);

        // Assert
        AiSourceTable table = source!.Data.Tables.Single();

        using (Assert.Multiple())
        {
            await Assert.That(source.Data.Facts).IsEquivalentTo([
                new AiSourceFact("From", "1 Nov 2026"), new AiSourceFact("Money out", "1,546.71"),
                new AiSourceFact("Transactions", "1,200"), new AiSourceFact("Interest rate", "5.5"),
                new AiSourceFact("Tags", "Eating out, Takeaways"),
                new AiSourceFact("More than shown", "No"), new AiSourceFact("First, money in", "5.00")
            ], CollectionOrdering.Matching);

            await Assert.That(table.Title).IsEqualTo("Groups");

            await Assert.That(table.Columns)
                .IsEquivalentTo(["Name", "Money out", "Pending"], CollectionOrdering.Matching);

            await Assert.That(table.Rows[0]).IsEquivalentTo(["Groceries", "300.00", ""], CollectionOrdering.Matching);
            await Assert.That(table.Rows[1]).IsEquivalentTo(["Takeaways", "4.50", "Yes"], CollectionOrdering.Matching);
        }
    }

    [Test]
    [Arguments("""{"transactions":0,"link":"/Reports"}""", true)]
    [Arguments("""{"transactions":[],"link":"/Transactions"}""", true)]
    [Arguments("""{"groups":[],"link":"/Reports"}""", true)]
    [Arguments("""{"first":{"transactions":0,"link":"/Reports"},"second":{"transactions":0}}""", true)]
    [Arguments("""{"first":{"transactions":0,"link":"/Reports"},"second":{"transactions":2}}""", false)]
    [Arguments("""{"transactions":3,"link":"/Reports"}""", false)]
    [Arguments("""{"totalOwed":0,"link":"/Debts"}""", false)]
    [Arguments("""{"debts":[],"totalOwed":0,"link":"/Debts"}""", true)]
    [Arguments("""{"payments":[],"due":0,"link":"/Bills?month=2026-05"}""", true)]
    [Arguments("""{"goals":[],"link":"/SavingsGoals"}""", true)]
    [Arguments("""{"budgets":[],"unbudgeted":20,"link":"/Budgets"}""", false)]
    public async Task Find_SaysWhenNothingWasFound(string result, bool expected)
    {
        // Act
        AiSource? source = Find("get_totals", "{}", result);

        // Assert
        await Assert.That(source!.FoundNothing).IsEqualTo(expected);
    }

    [Test]
    public async Task Find_Refusal_IsNotASource()
    {
        // Act and assert
        await Assert.That(Find("get_totals", """{"tags":["Food"]}""",
            """{"problem":"No tag","tags":["Restaurants"]}"""))
            .IsNull();
    }

    [Test]
    public async Task Find_LinkInsideTheResult_IsFound()
    {
        // Act
        AiSource? source = Find("compare_periods", "{}", """{"first":{"link":"https://f.example.test/Reports"}}""");

        // Assert
        await Assert.That(source!.Path).IsEqualTo("/Reports");
    }

    [Test]
    public async Task Find_SameToolAskedSomethingElse_IsAnotherSource()
    {
        // Arrange
        SourceFinder finder = new();

        // Act
        AiSource? first = Find("get_totals", """{"tags":["A"]}""", """{"link":"/Reports"}""", finder);
        AiSource? second = Find("get_totals", """{"tags":["B"]}""", """{"link":"/Reports"}""", finder);
        AiSource? again = Find("get_totals", """{"tags":["B"]}""", """{"link":"/Reports"}""", finder);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(first).IsNotNull();
            await Assert.That(second).IsNotNull();
            await Assert.That(again).IsNull();
        }
    }

    [Test]
    public async Task Find_NoLink_IsNotASource()
    {
        // Act and assert
        await Assert.That(Find("get_today", "{}", """{"today":"2026-11-29"}""")).IsNull();
    }

    [Test]
    public async Task Find_ResultToOpen_GivesItsButtonsLabel_LeftOutOfTheData()
    {
        // Act
        AiSource? source = Find("draft_rule", "{}", """
            {"wouldChange":3,"link":"/Rules/new?draft=abc","openLabel":"Check and save the rule"}
            """);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(source!.Path).IsEqualTo("/Rules/new?draft=abc");
            await Assert.That(source.OpenLabel).IsEqualTo("Check and save the rule");
            await Assert.That(source.Data.Facts.Select(static x => x.Value)).DoesNotContain("Check and save the rule");
        }
    }

    [Test]
    public async Task Find_ResultOnlyToCheck_HasNoButton()
    {
        // Act
        AiSource? source = Find("get_totals", "{}", """{"link":"/Reports"}""");

        // Assert
        await Assert.That(source!.OpenLabel).IsNull();
    }

    private static AiSource? Find(string tool, string arguments, string result, SourceFinder? finder = null)
    {
        finder ??= new SourceFinder();

        finder.Find(new FunctionCallContent("call-1", tool,
            JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments)));

        return finder.Find(new FunctionResultContent("call-1", JsonSerializer.Deserialize<JsonElement>(result)));
    }
}
