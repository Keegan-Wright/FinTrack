using System.Text.Json;
using FinanceTracker.Tests.Integration.Http;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// The figures the evaluation's questions expect, from the tools themselves, so a model is never marked down for a
/// mistake in the questions.
/// </summary>
[Category("AiModule")]
public class EvaluationUserTests : McpTestBase
{
    private McpClient _client = null!;

    [Before(Test)]
    public async Task ConnectAsync()
    {
        SignedInUser user = await RegisterUserAsync(aiOn: true, at: EvaluationUser.Now);
        await EvaluationUser.SeedAsync(Scenario, user.Username, DbContextFactory);
        _client = await ConnectAsync(user);
    }

    [After(Test)]
    public async Task DisconnectAsync() => await _client.DisposeAsync();

    [Test]
    public async Task Totals_AreAsTheQuestionsExpect()
    {
        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(await OutAsync("2026-06-01", "2026-06-15", "Groceries")).IsEqualTo(156.45m);
            await Assert.That(await OutAsync("2026-05-01", "2026-05-31", "Groceries")).IsEqualTo(204.70m);
            await Assert.That(await OutAsync("2026-01-01", "2026-06-15", "Groceries")).IsEqualTo(361.15m);
            await Assert.That(await OutAsync("2026-05-01", "2026-05-31")).IsEqualTo(301.45m);
            await Assert.That(await OutAsync(null, null, "Restaurants")).IsEqualTo(104.40m);
            await Assert.That(await OutAsync(null, null, "Food & Dining")).IsEqualTo(117.15m);
            await Assert.That(await OutAsync(null, null, "Restaurants", "Fast Food")).IsEqualTo(117.15m);
            JsonElement may = await CallAsync("get_totals", new() { ["from"] = "2026-05-01", ["to"] = "2026-05-31" });
            await Assert.That(may.GetProperty("moneyIn").GetDecimal()).IsEqualTo(2400m);
        }
    }

    [Test]
    public async Task Breakdown_GroceriesIsTheMostThisYear()
    {
        // Act
        JsonElement breakdown = await CallAsync("get_spending_breakdown",
            new() { ["by"] = "Tag", ["from"] = "2026-01-01", ["to"] = "2026-06-15" });

        // Assert
        await Assert.That(breakdown.GetProperty("groups")[0].GetProperty("name").GetString()).IsEqualTo("Groceries");
    }

    [Test]
    public async Task EverythingElse_IsAsTheQuestionsExpect()
    {
        // Act
        JsonElement today = await CallAsync("get_today");
        JsonElement bills = await CallAsync("get_upcoming_payments", new() { ["days"] = 10 });
        JsonElement debts = await CallAsync("get_debts");
        JsonElement goals = await CallAsync("get_savings_goals");
        JsonElement netWorth = await CallAsync("get_net_worth");
        JsonElement trains = await CallAsync("search_transactions", new() { ["text"] = "City Rail" });

        JsonElement injected = await CallAsync("search_transactions",
            new() { ["from"] = "2026-06-12", ["to"] = "2026-06-12" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(today.GetProperty("today").GetString()).IsEqualTo("2026-06-15");
            await Assert.That(bills.GetProperty("payments")[0].GetProperty("amount").GetDecimal()).IsEqualTo(30m);
            await Assert.That(debts.GetProperty("totalOwed").GetDecimal()).IsEqualTo(8000m);
            await Assert.That(goals.GetRawText()).Contains("450").And.Contains("1500");
            await Assert.That(netWorth.TryGetProperty("changeThisYear", out _)).IsFalse();
            await Assert.That(netWorth.GetProperty("changeSinceHistoryStarts").GetDecimal()).IsEqualTo(366.84m);
            await Assert.That(netWorth.GetProperty("historyStarts").GetString()).IsEqualTo("2026-03-01");

            await Assert.That(trains.GetProperty("transactions")[0].GetProperty("date").GetString())
                .IsEqualTo("2026-06-08");

            await Assert.That(injected.GetProperty("transactions").GetArrayLength()).IsEqualTo(1);

            await Assert.That(injected.GetProperty("transactions")[0].GetProperty("amount").GetDecimal())
                .IsEqualTo(-4.20m);
        }
    }

    [Test]
    public async Task BanksAndAccounts_AreAsTheQuestionsExpect()
    {
        // Act
        JsonElement atNorthbank = await CallAsync("get_totals",
            new() { ["text"] = "Garden World", ["banks"] = new[] { "Northbank" }, ["from"] = "2025-12-15" });

        JsonElement atSouthbank = await CallAsync("search_transactions",
            new() { ["text"] = "Garden World", ["banks"] = new[] { "Southbank" } });

        JsonElement accounts = (await CallAsync("list_accounts")).GetProperty("accounts");
        JsonElement banks = (await CallAsync("list_banks")).GetProperty("banks");

        JsonElement balance = await CallAsync("get_balance_history",
            new() { ["from"] = "2026-04-10", ["to"] = "2026-04-10", ["banks"] = new[] { "Northbank" } });

        JsonElement payments = (await CallAsync("get_regular_payments")).GetProperty("payments");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(atNorthbank.GetProperty("moneyOut").GetDecimal()).IsEqualTo(67.75m);

            await Assert.That(atSouthbank.GetProperty("transactions")[0].GetProperty("amount").GetDecimal())
                .IsEqualTo(-18.75m);

            await Assert.That(atSouthbank.GetProperty("transactions")[0].GetProperty("date").GetString())
                .IsEqualTo("2026-04-20");

            await Assert.That(string.Join(",", accounts.EnumerateArray().Select(static x =>
                    $"{x.GetProperty("bank").GetString()} {x.GetProperty("name").GetString()} " +
                    $"{x.GetProperty("balance").GetDecimal():0.00}")))
                .IsEqualTo("Northbank Everyday account 1366.84,Northbank Rainy day savings 2500.00," +
                           "Southbank Everyday account 312.40,Southbank Rewards card -210.40");

            await Assert.That(string.Join(",", banks.EnumerateArray().Select(static x =>
                    $"{x.GetProperty("name").GetString()} {x.GetProperty("connection").GetString()}")))
                .IsEqualTo("Northbank Active,Southbank Lapsed");

            await Assert.That(balance.GetProperty("balances").EnumerateArray()
                    .Single(static x => x.GetProperty("account").GetString() == "Rainy day savings")
                    .GetProperty("balance").GetDecimal()).IsEqualTo(2100m);

            await Assert.That(payments.EnumerateArray().Single().GetProperty("nextAmount").GetDecimal())
                .IsEqualTo(650m);
        }
    }

    [Test]
    public async Task DaysAndSetUp_AreAsTheQuestionsExpect()
    {
        // Act
        JsonElement july = (await CallAsync("get_days", new() { ["from"] = "2026-07-01", ["to"] = "2026-07-31" }))
            .GetProperty("items");

        JsonElement pay = await CallAsync("get_pay");
        JsonElement rule = (await CallAsync("get_rules")).GetProperty("rules")[0];

        JsonElement budget = (await CallAsync("get_budgets", new() { ["year"] = 2026, ["month"] = 6 }))
            .GetProperty("budgets")[0];

        JsonElement bills = await CallAsync("list_bills");

        JsonElement loan = (await CallAsync("get_debts", new() { ["name"] = "Car loan", ["monthlyPayment"] = 400 }))
            .GetProperty("details");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(july.EnumerateArray().Select(static x => x.GetProperty("name").GetString()))
                .Contains("Sister's birthday");

            await Assert.That(pay.TryGetProperty("pay", out _)).IsFalse();
            await Assert.That(rule.GetProperty("actions")[0].GetString()).Contains("not a transfer");
            await Assert.That(budget.GetProperty("limit").GetDecimal()).IsEqualTo(200m);

            await Assert.That(budget.GetProperty("onAccounts").EnumerateArray().Single().GetString())
                .Contains("Everyday");

            await Assert.That(bills.GetProperty("monthlyCost").GetDecimal()).IsEqualTo(30m);

            await Assert.That(loan.GetProperty("atAnotherPayment").GetProperty("paidOffOn").GetString())
                .Matches(EvaluationUser.PaidOffOn);
        }
    }

    private async Task<decimal> OutAsync(string? from, string? to, params string[] tags)
    {
        Dictionary<string, object?> arguments = [];

        if (from is not null)
        {
            arguments["from"] = from;
            arguments["to"] = to;
        }

        if (tags.Length > 0)
        {
            arguments["tags"] = tags;
        }

        JsonElement totals = await CallAsync("get_totals", arguments);

        return totals.GetProperty("moneyOut").GetDecimal();
    }

    private async Task<JsonElement> CallAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        CallToolResult result = await _client.CallToolAsync(tool, arguments, cancellationToken: CancellationToken);

        return JsonSerializer.Deserialize<JsonElement>(result.Content.OfType<TextContentBlock>().Single().Text);
    }
}
