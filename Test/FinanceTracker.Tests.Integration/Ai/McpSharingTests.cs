using System.Text.Json;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Sharing;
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
/// What the tools give of what's shared, the same as the app's pages. Sam has two accounts and shares one of them with
/// Alex, along with a budget on the other.
/// </summary>
[Category("AiModule")]
public class McpSharingTests : McpTestBase
{
    private const string Shared = "Shared account";
    private const string Hidden = "Hiddenmark account";
    private const decimal HiddenAmount = 731.19m;

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);

    private McpClient _asAlex = null!;
    private McpClient _asSam = null!;

    [Before(Test)]
    public async Task ConnectAsync()
    {
        SignedInUser alex = await RegisterUserAsync(aiOn: true, at: Now);
        SignedInUser sam = await RegisterUserAsync(aiOn: true, at: Now);

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("alex-bank", alex.Username, Bank))
            .Do(s => s.BankAccountScenario.WithAccount("alex", "alex-bank", Named("Own account")))
            .Do(s => s.BankAccountScenario.WithStandingOrders("alex", Pays("Own payee")))
            .Do(s => s.BankConnectionScenario.WithConnection("sam-bank", sam.Username, Bank))
            .Do(s => s.BankAccountScenario.WithAccount("shared", "sam-bank", Named(Shared)))
            .Do(s => s.BankAccountScenario.WithStandingOrders("shared", Pays("Sharedmark payee")))
            .Do(s => s.TransactionScenario.WithTransactions("shared", [Spent("Shared shop", 12m)]))
            .Do(s => s.BankAccountScenario.WithAccount("hidden", "sam-bank", Named(Hidden)))
            .Do(s => s.BankAccountScenario.WithBalance("hidden",
                new AccountBalance(HiddenAmount, HiddenAmount, Now.UtcDateTime)))
            .Do(s => s.BankAccountScenario.WithStandingOrders("hidden", Pays("Hiddenmark payee")))
            .Do(s => s.TransactionScenario.WithTransactions("hidden", [Spent("Hiddenmark shop", 41m)]));

        ISharingService samSharing = ApiFor(sam).Get<ISharingService>();
        InviteOutcome sent = await samSharing.InviteAsync(new InviteToShare { Who = alex.Username }, CancellationToken);
        await ApiFor(alex).Get<ISharingService>().AcceptAsync(sent.Link!.Id, CancellationToken);

        Budget budget = await ApiFor(sam).Get<IBudgetsService>().AddBudgetAsync(new SaveBudget
        {
            Name = "Shared budget",
            AccountIds = [Scenario.AccountMappings["shared"], Scenario.AccountMappings["hidden"]],
            MonthlyLimit = 900m,
            RolloverMode = RolloverMode.None
        }, CancellationToken);

        await samSharing.ChangeAccountSharesAsync(sent.Link.Id, new ChangeAccountShares
        {
            Accounts =
            [
                new AccountShareChoice { AccountId = Scenario.AccountMappings["shared"], Mode = ShareMode.ReadOnly }
            ]
        }, CancellationToken);

        await samSharing.ChangeItemSharesAsync(sent.Link.Id, new ChangeItemShares
        {
            Items =
            [
                new ItemShareChoice { Kind = SharedItemKind.Budget, ItemId = budget.Id, Mode = ShareMode.ReadOnly }
            ]
        }, CancellationToken);

        _asAlex = await ConnectAsync(alex);
        _asSam = await ConnectAsync(sam);
    }

    [After(Test)]
    public async Task DisconnectAsync()
    {
        await _asAlex.DisposeAsync();
        await _asSam.DisposeAsync();
    }

    [Test]
    public async Task ASharedBudget_IsGiven_WithoutTheNameOfAnAccountThatIsntShared()
    {
        // Act
        Dictionary<string, object?> june = new() { ["year"] = 2026, ["month"] = 6 };
        JsonElement asAlex = (await CallAsync(_asAlex, "get_budgets", june)).GetProperty("budgets")[0];
        JsonElement asSam = (await CallAsync(_asSam, "get_budgets", june)).GetProperty("budgets")[0];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(asAlex.GetProperty("name").GetString()).IsEqualTo("Shared budget");

            await Assert.That(Accounts(asAlex)).Contains("A private account").And.DoesNotContain("Hiddenmark")
                .And.Contains(Shared);

            await Assert.That(Accounts(asSam)).Contains(Hidden).And.DoesNotContain("private");
        }
    }

    [Test]
    public async Task RegularPayments_AreOnlyTheUsersOwn()
    {
        // Act
        JsonElement payments = (await CallAsync(_asAlex, "get_regular_payments", [])).GetProperty("payments");

        // Assert
        await Assert.That(payments.EnumerateArray().Single().GetProperty("payee").GetString()).IsEqualTo("Own payee");
    }

    [Test]
    public async Task NoTool_GivesAnythingOfTheAccountThatIsntShared()
    {
        // Arrange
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
            // A note on everything, so its preview would show what isn't shared if it leaked
            ["draft_rule"] = new()
            {
                ["conditions"] = new[] { new { field = "Amount", @operator = "GreaterThan", value = "0" } },
                ["note"] = "Checked"
            },
            ["draft_saved_view"] = new() { ["name"] = "Groceries", ["text"] = "grocer" }
        };

        List<string> givesShared = [];

        // Act and assert
        using (Assert.Multiple())
        {
            foreach (McpClientTool tool in await _asAlex.ListToolsAsync(cancellationToken: CancellationToken))
            {
                string text =
                    (await CallAsync(_asAlex, tool.Name, needed.GetValueOrDefault(tool.Name, []))).GetRawText();

                await Assert.That(text).DoesNotContain("Hiddenmark").And.DoesNotContain("731.19")
                    .Because($"{tool.Name} should give nothing of it");

                if (text.Contains("Shared", StringComparison.Ordinal))
                {
                    givesShared.Add(tool.Name);
                }
            }

            // What is shared does show
            await Assert.That(givesShared).Contains("list_accounts").And.Contains("list_banks")
                .And.Contains("search_transactions").And.Contains("get_days").And.Contains("get_budgets");
        }
    }

    private static string Accounts(JsonElement budget) => budget.GetProperty("onAccounts").GetRawText();

    private async Task<JsonElement> CallAsync(McpClient client, string tool, Dictionary<string, object?> arguments)
    {
        CallToolResult result = await client.CallToolAsync(tool, arguments, cancellationToken: CancellationToken);
        string text = string.Concat(result.Content.OfType<TextContentBlock>().Select(static x => x.Text));
        await Assert.That(result.IsError).IsNotEqualTo(true).Because($"{tool} answered {text}");

        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static BankConnection Bank(Guid userId) => new(userId, $"ob-{Guid.NewGuid():N}", "Example Bank", "code",
        ["accounts"], [1], Now.UtcDateTime, Now.UtcDateTime.AddDays(80));

    private static Func<Guid, Guid, BankAccount> Named(string name) => (userId, connectionId) =>
        new BankAccount(userId, connectionId, $"acc-{Guid.NewGuid():N}", "TRANSACTION", name, "GBP");

    private static StandingOrderDetails Pays(string payee) =>
        new StandingOrderDetailsFaker().Generate() with { Payee = payee };

    private static TransactionDetails Spent(string description, decimal amount) =>
        new($"tx-{Guid.NewGuid():N}", description, TransactionType.Debit, "PURCHASE", -amount, "GBP",
            Now.UtcDateTime.AddDays(-5), false, [], TransactionMetadata.None, false);
}
