using System.Net;
using System.Text.Json;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.NetWorth;
using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace FinanceTracker.Tests.Integration.Ai;

/// <summary>
/// That every tool only ever reads the data of the token's own user. Two users have some of everything, each named and
/// priced so it's known whose it is, and nothing is shared between them.
/// </summary>
[Category("AiModule")]
public class McpIsolationTests : McpTestBase
{
    private const string AnnsMark = "Annsmark";
    private const string BobsMark = "Bobsmark";
    private const decimal AnnsAmount = 731.19m;
    private const decimal BobsAmount = 468.53m;

    /// <summary>
    /// The overdraft fee each is charged, for the unusual activity tool to find.
    /// </summary>
    private const decimal Fee = 7.25m;

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 15);

    /// <summary>
    /// What the tools that need something are given.
    /// </summary>
    private static readonly Dictionary<string, Dictionary<string, object?>> Needed = new()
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
        ["get_days"] = new() { ["from"] = "2026-06-01", ["to"] = "2026-07-01" },
        ["get_trends"] = new() { ["from"] = "2026-05-01", ["to"] = "2026-06-30" },
        ["get_needs_and_wants"] = new() { ["from"] = "2026-05-01", ["to"] = "2026-06-30" },
        ["compare_categories"] = new() { ["month"] = "2026-06-01", ["againstMonth"] = "2026-05-01" },
        ["get_places"] = new() { ["to"] = "2026-06-30" },
        // The plan too, as it lists the debts again
        ["get_debts"] = new() { ["planExtra"] = 0 },
        // A note on everything, so its preview shows the user's own transactions
        ["draft_rule"] = new()
        {
            ["conditions"] = new[] { new { field = "Amount", @operator = "GreaterThan", value = "0" } },
            ["note"] = "Checked"
        },
        ["draft_saved_view"] = new() { ["name"] = "Groceries", ["text"] = "grocer" }
    };

    /// <summary>
    /// The tools with nothing of the user's own in what's seeded, the date and the pay it takes months to pick up, a
    /// drafted view, which only holds what it was asked for, and inflation, which needs a year more history.
    /// </summary>
    private static readonly HashSet<string> NothingOfTheirs =
        ["get_today", "get_pay", "draft_saved_view", "get_inflation"];

    private SignedInUser _ann = null!;
    private SignedInUser _bob = null!;
    private McpClient _asAnn = null!;
    private McpClient _asBob = null!;

    [Before(Test)]
    public async Task ConnectAsync()
    {
        _ann = await RegisterUserAsync(aiOn: true, at: Now);
        _bob = await RegisterUserAsync(aiOn: true, at: Now);
        await SeedAsync(_ann, AnnsMark, AnnsAmount);
        await SeedAsync(_bob, BobsMark, BobsAmount);
        _asAnn = await ConnectAsync(_ann);
        _asBob = await ConnectAsync(_bob);
    }

    [After(Test)]
    public async Task DisconnectAsync()
    {
        await _asAnn.DisposeAsync();
        await _asBob.DisposeAsync();
    }

    [Test]
    public async Task EveryTool_GivesTheUsersOwnData_AndNeverTheOthers()
    {
        // Act
        Dictionary<string, string> anns = await CallEveryToolAsync(_asAnn);
        Dictionary<string, string> bobs = await CallEveryToolAsync(_asBob);

        // Assert
        using (Assert.Multiple())
        {
            foreach (string tool in anns.Keys)
            {
                // That each sees their own proves the other's would have shown
                if (!NothingOfTheirs.Contains(tool))
                {
                    await Assert.That(IsOf(anns[tool], AnnsMark, AnnsAmount)).IsTrue()
                        .Because($"{tool} should give Ann's own, it gave {anns[tool]}");

                    await Assert.That(IsOf(bobs[tool], BobsMark, BobsAmount)).IsTrue()
                        .Because($"{tool} should give Bob's own, it gave {bobs[tool]}");
                }

                await Assert.That(IsOf(anns[tool], BobsMark, BobsAmount)).IsFalse()
                    .Because($"{tool} gave Ann what's Bob's, {anns[tool]}");

                await Assert.That(IsOf(bobs[tool], AnnsMark, AnnsAmount)).IsFalse()
                    .Because($"{tool} gave Bob what's Ann's, {bobs[tool]}");
            }
        }
    }

    [Test]
    public async Task AskingForTheOthersByIdOrName_IsRefusedWithoutThem()
    {
        // Arrange, Ann's, asked for by Bob who can't have known them
        object accounts = new[] { Scenario.AccountMappings[$"{AnnsMark} account"] };
        object banks = new[] { $"{AnnsMark} bank" };
        object tags = new[] { $"{AnnsMark} tag" };

        List<(string Tool, Dictionary<string, object?> Arguments)> calls =
        [
            ("get_totals", new() { ["accountIds"] = accounts }),
            ("get_totals", new() { ["banks"] = banks }),
            ("get_totals", new() { ["tags"] = tags }),
            ("get_spending_breakdown", new() { ["by"] = "Tag", ["accountIds"] = accounts }),
            ("get_spending_breakdown", new() { ["by"] = "Account", ["banks"] = banks }),
            ("compare_periods", new(Needed["compare_periods"]) { ["accountIds"] = accounts }),
            ("search_transactions", new() { ["accountIds"] = accounts }),
            ("search_transactions", new() { ["banks"] = banks }),
            ("get_balance_history", new() { ["accountIds"] = accounts }),
            ("get_regular_payments", new() { ["accountIds"] = accounts }),
            ("get_debts", new() { ["name"] = $"{AnnsMark} debt" }),
            ("get_debts", new() { ["name"] = $"{AnnsMark} debt", ["monthlyPayment"] = 100 }),
            ("get_savings_goals", new() { ["name"] = $"{AnnsMark} goal" })
        ];

        // Act and assert
        using (Assert.Multiple())
        {
            foreach ((string tool, Dictionary<string, object?> arguments) in calls)
            {
                string text = await CallAsync(_asBob, tool, arguments);
                JsonElement refusal = JsonSerializer.Deserialize<JsonElement>(text);

                await Assert.That(refusal.TryGetProperty("problem", out _)).IsTrue()
                    .Because($"{tool} should be refused, it gave {text}");

                await Assert.That(text).DoesNotContain(Written(AnnsAmount));
            }
        }
    }

    [Test]
    public async Task SearchingForTheOthersText_FindsNothing()
    {
        // Act
        string found = await CallAsync(_asBob, "search_transactions", new() { ["text"] = AnnsMark });
        string totals = await CallAsync(_asBob, "get_totals", new() { ["text"] = AnnsMark });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(JsonSerializer.Deserialize<JsonElement>(found).GetProperty("transactions")
                .GetArrayLength()).IsEqualTo(0);

            await Assert.That(JsonSerializer.Deserialize<JsonElement>(totals).GetProperty("transactions").GetInt32())
                .IsEqualTo(0);
        }
    }

    [Test]
    public async Task ATokenSentWithTheOthersCookie_ActsAsTheTokensUser()
    {
        // Arrange, signed in as Ann in the browser, with Bob's token
        string cookies = string.Join("; ", _ann.Client.Cookies.GetCookies(App.WebBaseAddress)
            .Select(static x => $"{x.Name}={x.Value}"));

        using HttpRequestMessage request = new(HttpMethod.Post, McpPath);
        request.Headers.Authorization = new("Bearer", await TokenForAsync(_bob, Domain.Identity.TokenScope.Ai));
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");

        request.Content = System.Net.Http.Json.JsonContent.Create(new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "tools/call",
            @params = new { name = "list_accounts", arguments = new { } }
        });

        // Act, the client sends Ann's cookies
        using HttpResponseMessage response =
            await _ann.Client.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken);

        string body = await response.Content.ReadAsStringAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cookies).Contains(".AspNetCore.Identity.Application");
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
            await Assert.That(body).Contains(BobsMark).And.DoesNotContain(AnnsMark);
        }
    }

    [Test]
    public async Task ManyCallsAtOnce_NeverMixUsers()
    {
        // Act, interleaved
        List<Task<(string Own, string Other, string Text)>> calls = [];

        for (int i = 0; i < 25; i++)
        {
            calls.Add(AsAsync(_asAnn, AnnsMark, BobsMark));
            calls.Add(AsAsync(_asBob, BobsMark, AnnsMark));
        }

        (string Own, string Other, string Text)[] results = await Task.WhenAll(calls);

        // Assert
        using (Assert.Multiple())
        {
            foreach ((string own, string other, string text) in results)
            {
                await Assert.That(text).Contains(own).And.DoesNotContain(other);
            }
        }
    }

    private async Task<(string Own, string Other, string Text)> AsAsync(McpClient client, string own, string other) =>
        (own, other, await CallAsync(client, "search_transactions", []));

    private async Task<Dictionary<string, string>> CallEveryToolAsync(McpClient client)
    {
        Dictionary<string, string> answers = [];

        foreach (McpClientTool tool in await client.ListToolsAsync(cancellationToken: CancellationToken))
        {
            answers[tool.Name] = await CallAsync(client, tool.Name, Needed.GetValueOrDefault(tool.Name, []));
        }

        return answers;
    }

    private async Task<string> CallAsync(McpClient client, string tool, Dictionary<string, object?> arguments)
    {
        CallToolResult result = await client.CallToolAsync(tool, arguments, cancellationToken: CancellationToken);
        string text = string.Concat(result.Content.OfType<TextContentBlock>().Select(static x => x.Text));
        await Assert.That(result.IsError).IsNotEqualTo(true).Because($"{tool} answered {text}");

        return text;
    }

    private static bool IsOf(string text, string mark, decimal amount) =>
        text.Contains(mark, StringComparison.OrdinalIgnoreCase)
        || text.Contains(Written(amount), StringComparison.Ordinal)
        || text.Contains($"\"middle\": {Written(NetWorthToday(amount))}", StringComparison.Ordinal);

    /// <summary>
    /// The user's net worth today in whole pounds, their balance and their car, as the projection starts from it.
    /// </summary>
    /// <param name="amount">The user's amount, both their balance and their car's value.</param>
    private static decimal NetWorthToday(decimal amount) => Math.Round(amount * 2, MidpointRounding.AwayFromZero);

    private static string Written(decimal amount) =>
        amount.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Gives a user some of everything, all of it named with <paramref name="mark"/>.
    /// </summary>
    private async Task SeedAsync(SignedInUser user, string mark, decimal amount)
    {
        string account = $"{mark} account";

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection($"{mark} bank", user.Username, userId =>
                new BankConnection(userId, $"ob-{mark}", $"{mark} bank", "code", ["accounts"], [1], Now.UtcDateTime,
                    Now.UtcDateTime.AddDays(80))))
            .Do(s => s.BankAccountScenario.WithAccount(account, $"{mark} bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, $"acc-{mark}", "TRANSACTION", account, "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance(account, new AccountBalance(amount, amount, Now.UtcDateTime)))
            .Do(s => s.BankAccountScenario.WithStandingOrders(account, new StandingOrderDetailsFaker().Generate() with
            {
                Payee = $"{mark} payee"
            }))
            .Do(s => s.TransactionScenario.WithTransactions(account,
            [
                // The fee is part of the amount, so the user's spending still adds up to it
                new TransactionDetails($"tx-{mark}", $"{mark} shop", TransactionType.Debit, "PURCHASE",
                    -(amount - Fee), "GBP", Now.UtcDateTime.AddDays(-5), false, [$"{mark} tag"],
                    TransactionMetadata.None, false),
                new TransactionDetails($"fee-{mark}", $"{mark} overdraft fee", TransactionType.Debit, "PURCHASE",
                    -Fee, "GBP", Now.UtcDateTime.AddDays(-4), false, [], TransactionMetadata.None, false)
            ]))
            .Do(s => s.BillScenario.WithBill($"{mark} bill", user.Username, account, (userId, accountId) =>
                new Bill(userId, accountId, $"{mark} bill", $"{mark} bill payee", BillFrequency.Monthly, 30m,
                    Today.AddDays(5), BillSource.Manual)))
            .Do(s => s.DebtScenario.WithDebt($"{mark} debt", user.Username, userId =>
                new Debt(userId, $"{mark} debt", $"{mark} lender", 8000m, Today, 6.9m, 250m)))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal($"{mark} goal", user.Username, userId =>
                new SavingsGoal(userId, $"{mark} goal", 450m, 100m, 1500m, Now.UtcDateTime.AddMonths(10))))
            .Do(s => s.ClassificationScenario.WithClassification($"{mark} tag", user.Username, $"{mark} own tag"))
            .Do(s => s.BudgetScenario.WithBudget($"{mark} budget", user.Username, userId =>
                new Budget(userId, $"{mark} budget", [Scenario.ClassificationMappings[$"{mark} tag"]], [], 300m,
                    new BudgetMonth(2026, 1), RolloverMode.None)))
            .Do(s => s.BudgetScenario.WithBudget($"{mark} trip", user.Username, userId =>
                new Budget(userId, $"{mark} trip", [Scenario.ClassificationMappings[$"{mark} tag"]], [],
                    new OneOffBudgetDetails(Today.AddDays(-5), Today.AddDays(5), Today.AddDays(-5), amount, false))))
            .Do(s => s.RuleScenario.WithRule($"{mark} rule", user.Username, userId =>
                new Rule(userId, $"{mark} rule", 0, RuleMatchMode.All,
                    [new RuleCondition(RuleField.Description, RuleOperator.Contains, mark)],
                    [RuleAction.MarkNotATransfer()])))
            .Do(s => s.CalendarEventScenario.WithEvent($"{mark} event", user.Username, userId =>
                new CalendarEvent(userId, $"{mark} event", Today.AddDays(3), EventRecurrence.None)))
            .Do(s => s.CalendarEventScenario.WithEvent($"{mark} yearly cost", user.Username, userId =>
            {
                CalendarEvent yearly = new(userId, $"{mark} yearly cost", Today.AddDays(40), EventRecurrence.Yearly);
                yearly.SetSavingsTarget(120m);
                return yearly;
            }));

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BalanceSnapshot snapshot = new(user.UserId, Scenario.AccountMappings[account], Today.AddDays(-1),
            new AccountBalance(amount, amount, Now.UtcDateTime), BalanceSnapshotSource.Synced, isStale: false);

        context.BalanceSnapshots.Add(snapshot);
        context.Assets.Add(new Asset(user.UserId, $"{mark} car", AssetKind.Vehicle, amount, Today.AddDays(-30), null));
        context.Renewals.Add(new Renewal(user.UserId, $"{mark} insurance", RenewalKind.Insurance, Today.AddDays(30)));
        context.NetWorthSnapshots.Add(new NetWorthSnapshot(user.UserId, Today.AddDays(-1), [snapshot]));

        // A birth month, so the projection runs and names the user's debt paid off on the way
        ProjectionSettings projection = new(user.UserId);
        projection.ChangeAges(Today.AddYears(-40), ProjectionSettings.DefaultTargetAge);
        context.ProjectionSettings.Add(projection);

        PaydayAllocation allocation = new(user.UserId, Scenario.AccountMappings[account], AllocationBasis.FixedAmount,
            amount);

        allocation.ReplaceLines(
        [
            new AllocationLine(Guid.Empty, AllocationLineKind.Elsewhere, TargetId: null, Name: $"{mark} pension",
                AllocationDestination.OffFinTrack, DestinationAccountId: null, AllocationAmount.Fixed, Value: 10m,
                FullLimit: false)
        ]);

        context.PaydayAllocations.Add(allocation);

        // Descriptions are encrypted, so the payment is picked out once read
        Guid accountId = Scenario.AccountMappings[account];

        List<BankTransaction> payments = await context.BankTransactions.Where(x => x.AccountId == accountId)
            .ToListAsync(CancellationToken);

        BankTransaction shop = payments.Single(x => x.Description == $"{mark} shop");

        context.ExpectedMoney.Add(new ExpectedMoney(user.UserId, shop, Today.AddDays(-5), 20m, $"{mark} friend",
            Today.AddDays(10)));

        // Someone in the household who owes them a share of the shop
        HouseholdMember partner = new(user.UserId, mark, "Partner", monthlyIncome: null);
        context.HouseholdMembers.Add(partner);

        context.Settlements.Add(new Settlement(user.UserId, partner.Id, SettlementDirection.TheyPaid, 5m,
            Today.AddDays(-1), transactionId: null, note: $"{mark} cash", automatic: false));

        await context.SaveChangesAsync(CancellationToken);
    }
}
