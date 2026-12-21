using System.Text.Json;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace FinanceTracker.Tests.Integration.Ai;

/// <summary>
/// The tools over the app's real services, as an AI client calls them.
/// </summary>
[Category("AiModule")]
public class McpToolsTests : McpTestBase
{
    private const string Reference = "PRIVATE-REFERENCE";

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);

    private McpClient _client = null!;

    [Before(Test)]
    public async Task ConnectAsync()
    {
        SignedInUser user = await RegisterUserAsync(aiOn: true, at: Now);

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username, Bank("Example Bank")))
            .Do(s => s.BankConnectionScenario.WithConnection("other", user.Username, Bank("Other Bank")))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", Current))
            .Do(s => s.BankAccountScenario.WithAccount("elsewhere", "other", Current))
            .Do(s => s.BankAccountScenario.WithBalance("current", new AccountBalance(90m, 100m, Now.UtcDateTime)))
            .Do(s => s.BankAccountScenario.WithStandingOrders("current", new StandingOrderDetailsFaker().Generate() with
            {
                Payee = "Landlord", Reference = Reference
            }))
            .Do(s => s.TransactionScenario.WithTransactions("current",
                [
                    Spent("CORNER GROCER 1", 20m, new DateTime(2026, 2, 1)),
                    Spent("CORNER GROCER 2", 30m, new DateTime(2026, 6, 1))
                ]))
            .Do(s => s.TransactionScenario.WithTransactions("elsewhere",
                [Spent("CORNER GROCER 3", 7m, new DateTime(2026, 6, 2))]));

        _client = await ConnectAsync(user);
    }

    [After(Test)]
    public async Task DisconnectAsync() => await _client.DisposeAsync();

    [Test]
    public async Task EveryTool_Answers_WithoutAccountNumbersOrReferences()
    {
        // Arrange, what the ones that need something need
        Dictionary<string, Dictionary<string, object?>> needed = new()
        {
            ["get_spending_breakdown"] = new() { ["by"] = "Account" },
            ["compare_periods"] = new()
            {
                ["firstFrom"] = "2026-05-01",
                ["firstTo"] = "2026-05-31",
                ["secondFrom"] = "2026-06-01",
                ["secondTo"] = "2026-06-15"

            },
            ["get_bills"] = new() { ["year"] = 2026, ["month"] = 6 },
            ["get_budgets"] = new() { ["year"] = 2026, ["month"] = 6 },
            ["get_days"] = new() { ["from"] = "2026-06-01", ["to"] = "2026-06-15" },
            ["draft_rule"] = new()
            {
                ["conditions"] = new[] { new { field = "Counterparty", @operator = "Contains", value = "grocer" } },
                ["transfer"] = false
            },
            ["draft_saved_view"] = new() { ["name"] = "Groceries", ["text"] = "grocer" }
        };

        IList<McpClientTool> tools = await _client.ListToolsAsync(cancellationToken: CancellationToken);

        // Act and assert
        using (Assert.Multiple())
        {
            foreach (McpClientTool tool in tools)
            {
                CallToolResult result = await _client.CallToolAsync(tool.Name, needed.GetValueOrDefault(tool.Name, []),
                    cancellationToken: CancellationToken);

                string text = string.Concat(result.Content.OfType<TextContentBlock>().Select(static x => x.Text));
                await Assert.That(result.IsError).IsNotEqualTo(true).Because($"{tool.Name} answered {text}");

                await Assert.That(text).DoesNotContain(Reference).And.DoesNotContain("12345678")
                    .And.DoesNotContain("11-22-33").And.DoesNotContain("112233");
            }
        }
    }

    [Test]
    public async Task SpentAtAShop_OnOneBanksAccounts_InSomeMonths()
    {
        // Act, two accounts have the same name, and one payment is too early
        JsonElement totals = await CallAsync("get_totals", new()
        {
            ["text"] = "corner grocer", ["banks"] = new[] { "example" }, ["from"] = "2026-03-15"
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(totals.GetProperty("moneyOut").GetDecimal()).IsEqualTo(30m);
            await Assert.That(totals.GetProperty("transactions").GetInt32()).IsEqualTo(1);

            await Assert.That(totals.GetProperty("onAccounts")[0].GetString())
                .IsEqualTo("Everyday account (Example Bank)");
        }
    }

    [Test]
    public async Task Accounts_HaveTheirBankAndBalance()
    {
        // Act
        JsonElement accounts = (await CallAsync("list_accounts", [])).GetProperty("accounts");
        JsonElement payments = (await CallAsync("get_regular_payments", [])).GetProperty("payments");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts[0].GetProperty("bank").GetString()).IsEqualTo("Example Bank");
            await Assert.That(accounts[0].GetProperty("balance").GetDecimal()).IsEqualTo(100m);
            await Assert.That(accounts[1].TryGetProperty("balance", out _)).IsFalse();
            await Assert.That(payments[0].GetProperty("payee").GetString()).IsEqualTo("Landlord");
        }
    }

    private async Task<JsonElement> CallAsync(string tool, Dictionary<string, object?> arguments)
    {
        CallToolResult result =
            await _client.CallToolAsync(tool, arguments, cancellationToken: CancellationToken);

        return JsonSerializer.Deserialize<JsonElement>(result.Content.OfType<TextContentBlock>().Single().Text);
    }

    private static Func<Guid, BankConnection> Bank(string name) => userId => new BankConnection(userId,
        $"ob-{Guid.NewGuid():N}", name, "code", ["accounts"], [1], Now.UtcDateTime, Now.UtcDateTime.AddDays(80));

    private static BankAccount Current(Guid userId, Guid connectionId)
    {
        BankAccount account = new(userId, connectionId, $"acc-{Guid.NewGuid():N}", "TRANSACTION", "Everyday account",
            "GBP");

        account.UpdateIdentifier(AccountIdentifier.Create("11-22-33", "12345678", null));

        return account;
    }

    private static TransactionDetails Spent(string description, decimal amount, DateTime day) =>
        new($"tx-{Guid.NewGuid():N}", description, TransactionType.Debit, "PURCHASE", -amount, "GBP",
            DateTime.SpecifyKind(day.AddHours(12), DateTimeKind.Utc), false, [], TransactionMetadata.None, false);
}
