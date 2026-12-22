using System.Text.Json;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Ai;

public class SpendingToolsTests : AiToolTestBase
{
    private static readonly AccountInfo Current = Account("Current", "Example Bank");

    private readonly IReportService _reportService = Substitute.For<IReportService>();
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();

    public SpendingToolsTests()
    {
        Services.AddSingleton(_reportService);
        Services.AddSingleton(_transactionsService);

        _transactionsService.GetTagsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { "Eating out", "Takeaways", "Restaurants" }
                .Select(static x => new TransactionTagFilter { Tag = x })
                .ToAsyncEnumerable());

        HasAccounts(Current);

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SpentInTimePeriodReport>());
    }

    [Test]
    [Arguments("get_totals")]
    [Arguments("compare_periods")]
    public async Task UnknownTag_IsRefusedWithTheTagsThereAreAndNoFigures(string tool)
    {
        // Act
        JsonElement refusal = await CallAsync(tool, Arguments(tool, ["Takeaways", "Food"]));

        // Assert
        _reportService.DidNotReceiveWithAnyArgs().GetSpentInTimePeriodReportAsync(null!, CancellationToken.None);

        using (Assert.Multiple())
        {
            await Assert.That(refusal.GetProperty("problem").GetString()).Contains("no tag called Food,");

            await Assert.That(refusal.GetProperty("tags").EnumerateArray().Select(static x => x.GetString()!))
                .IsEquivalentTo(["Eating out", "Takeaways", "Restaurants"]);

            await Assert.That(refusal.TryGetProperty("moneyOut", out _)).IsFalse();
            await Assert.That(refusal.TryGetProperty("link", out _)).IsFalse();
        }
    }

    [Test]
    public async Task UnknownAccount_IsRefusedWithTheAccountsThereAre()
    {
        // Act
        JsonElement refusal = await CallAsync("get_totals", new { accountIds = new[] { Guid.NewGuid() } });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(refusal.GetProperty("problem").GetString()).Contains("no account");
            await Assert.That(refusal.GetProperty("accounts")[0].GetProperty("name").GetString()).IsEqualTo("Current");
        }
    }

    [Test]
    public async Task Tag_WithOtherCapitalsAndSpaces_IsTheUsersOwn()
    {
        // Act
        JsonElement totals = await CallAsync("get_totals", new { tags = new[] { " EATING Out " } });

        // Assert
        _reportService.Received(1).GetSpentInTimePeriodReportAsync(
            Arg.Is<FilterTransactions>(x => x.Tags!.Single() == "Eating out"), Arg.Any<CancellationToken>());

        await Assert.That(totals.GetProperty("tags")[0].GetString()).IsEqualTo("Eating out");
    }

    /// <summary>
    /// What a tool takes for some filters, no more as it refuses anything else.
    /// </summary>
    private static object Arguments(string tool, string[]? tags = null, string[]? banks = null, string? text = null)
    {
        if (tool == "get_totals")
        {
            return new { tags, banks, text };
        }

        return new
        {
            tags,
            banks,
            text,
            firstFrom = "2026-01-01",
            firstTo = "2026-01-31",
            secondFrom = "2026-02-01",
            secondTo = "2026-02-28"
        };
    }

    [Test]
    public async Task GetTotals_GivesMoneyOutAsAPositiveAmount()
    {
        // Arrange
        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new SpentInTimePeriodReport { TotalIn = 2000m, TotalOut = -750.5m,
                TotalTransactions = 12 } }
                .ToAsyncEnumerable());

        // Act
        JsonElement totals = await CallAsync("get_totals", new { from = "2026-05-01", to = "2026-05-31" });

        // Assert
        await Assert.That(totals.GetProperty("moneyIn").GetDecimal()).IsEqualTo(2000m);
        await Assert.That(totals.GetProperty("moneyOut").GetDecimal()).IsEqualTo(750.5m);
        await Assert.That(totals.GetProperty("net").GetDecimal()).IsEqualTo(1249.5m);
        await Assert.That(totals.GetProperty("transactions").GetInt32()).IsEqualTo(12);
        await Assert.That(totals.GetProperty("link").GetString()).IsEqualTo("/Reports#from=2026-05-01&to=2026-05-31");
    }

    [Test]
    [Arguments("get_totals")]
    [Arguments("compare_periods")]
    public async Task Bank_IsTheAccountsWithIt(string tool)
    {
        // Arrange, the same name with two banks
        AccountInfo savings = Account("Savings", "Example Bank UK");
        AccountInfo elsewhere = Account("Current", "Other Bank");
        HasAccounts(Current, savings, elsewhere);
        List<FilterTransactions> filters = [];

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Do<FilterTransactions>(filters.Add),
                Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SpentInTimePeriodReport>());

        // Act
        JsonElement result = await CallAsync(tool, Arguments(tool, banks: ["example bank"], text: "Corner Grocer"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(filters).IsNotEmpty();

            foreach (FilterTransactions filter in filters)
            {
                await Assert.That(filter.AccountIds!).IsEquivalentTo([Current.Id, savings.Id]);
                await Assert.That(filter.SearchTerm).IsEqualTo("Corner Grocer");
            }

            await Assert.That(result.GetProperty("link").GetString()).Contains($"account={savings.Id}")
                .And.Contains("text=Corner%20Grocer").And.DoesNotContain(elsewhere.Id.ToString());
        }
    }

    [Test]
    public async Task GetTotals_SaysTheAccountsAndTextItsNarrowedTo()
    {
        // Arrange
        HasAccounts(Current with { SharedBy = "Jane Doe" });

        // Act
        JsonElement totals = await CallAsync("get_totals", new { banks = new[] { "Example Bank" }, text = "Grocer" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(totals.GetProperty("onAccounts")[0].GetString())
                .IsEqualTo("Current (Example Bank, shared by Jane Doe)");

            await Assert.That(totals.GetProperty("text").GetString()).IsEqualTo("Grocer");
        }
    }

    [Test]
    [Arguments("get_totals", "Nowhere")]
    [Arguments("compare_periods", "Nowhere")]
    // Part of a word isn't the bank
    [Arguments("get_totals", "Exam")]
    public async Task UnknownBank_IsRefusedWithTheBanksThereAre(string tool, string bank)
    {
        // Act
        JsonElement refusal = await CallAsync(tool, Arguments(tool, banks: [bank]));

        // Assert
        _reportService.DidNotReceiveWithAnyArgs().GetSpentInTimePeriodReportAsync(null!, CancellationToken.None);

        using (Assert.Multiple())
        {
            await Assert.That(refusal.GetProperty("problem").GetString()).Contains($"a bank called {bank},");
            await Assert.That(refusal.GetProperty("banks")[0].GetString()).IsEqualTo("Example Bank");
        }
    }

    [Test]
    [Arguments("get_totals")]
    [Arguments("compare_periods")]
    public async Task TextThatsATag_FindingNothing_IsRefusedRatherThanZero(string tool)
    {
        // Act
        JsonElement refusal = await CallAsync(tool, Arguments(tool, text: "takeaways"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(refusal.GetProperty("problem").GetString())
                .Contains("Takeaways is one of the user's tags");

            await Assert.That(refusal.TryGetProperty("moneyOut", out _)).IsFalse();
        }
    }

    [Test]
    public async Task TextThatsATag_FindingSome_SaysItsATagToo()
    {
        // Arrange
        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new SpentInTimePeriodReport { TotalOut = -5m, TotalTransactions = 1 } }
                .ToAsyncEnumerable());

        // Act
        JsonElement totals = await CallAsync("get_totals", new { text = "Takeaways" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(totals.GetProperty("moneyOut").GetDecimal()).IsEqualTo(5m);
            await Assert.That(totals.GetProperty("note").GetString()).Contains("also one of the user's tags");
        }
    }

    [Test]
    public async Task AccountNotWithTheBank_IsRefusedRatherThanAllAccounts()
    {
        // Arrange
        HasAccounts(Current, Account("Savings", "Other Bank"));

        // Act
        JsonElement refusal = await CallAsync("get_totals",
            new { accountIds = new[] { Current.Id }, banks = new[] { "Other Bank" } });

        // Assert
        _reportService.DidNotReceiveWithAnyArgs().GetSpentInTimePeriodReportAsync(null!, CancellationToken.None);
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("None of those accounts");
    }

    [Test]
    public async Task GetSpendingBreakdown_ByAccount_SaysTheBank()
    {
        // Arrange
        _reportService.GetAccountBreakdownReportAsync(
                Arg.Is<FilterTransactions>(x => x.AccountIds!.Single() == Current.Id), Arg.Any<CancellationToken>())
            .Returns(new[] { new SpentInAccountReport { AccountId = Current.Id, AccountName = "Current" } }
                .ToAsyncEnumerable());

        // Act
        JsonElement breakdown =
            await CallAsync("get_spending_breakdown", new { by = "Account", banks = new[] { "Example Bank" } });

        // Assert
        await Assert.That(breakdown.GetProperty("groups")[0].GetProperty("name").GetString())
            .IsEqualTo("Current (Example Bank)");
    }

    [Test]
    [Arguments(null, null, "Everything up to today, as no dates were given")]
    [Arguments(null, "2026-05-31", "Everything up to 2026-05-31, as no start was given")]
    [Arguments("2026-05-01", null, "2026-05-01 up to today")]
    [Arguments("2026-05-01", "2026-05-31", "2026-05-01 to 2026-05-31")]
    public async Task GetTotals_SaysTheDatesItCovers(string? from, string? to, string expected)
    {
        // Arrange
        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SpentInTimePeriodReport>());

        // Act
        JsonElement totals = await CallAsync("get_totals", new { from, to, tags = new[] { "Eating out" } });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(totals.GetProperty("period").GetString()).IsEqualTo(expected);
            await Assert.That(totals.GetProperty("tags")[0].GetString()).IsEqualTo("Eating out");
        }
    }

    [Test]
    public async Task GetTotals_FiltersWholeDaysAndTheGivenAccountsAndTags()
    {
        // Arrange
        FilterTransactions? filter = null;

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Do<FilterTransactions>(x => filter = x),
                Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<SpentInTimePeriodReport>());

        // Act
        await CallAsync("get_totals",
            new
            {
                from = "2026-05-01", to = "2026-05-31", accountIds = new[] { Current.Id }, tags = new[] { "Takeaways" }
            });

        // Assert
        await Assert.That(filter!.FromDate).IsEqualTo(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        await Assert.That(filter.ToDate).IsEqualTo(new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(-1));
        await Assert.That(filter.AccountIds!).IsEquivalentTo([Current.Id]);
        await Assert.That(filter.Tags!).IsEquivalentTo(["Takeaways"]);
    }

    [Test]
    public async Task GetSpendingBreakdown_ByTag_SaysTagsOverlap()
    {
        // Arrange
        _reportService.GetCategoryBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new SpentInCategoryReport { Category = "Groceries" } }.ToAsyncEnumerable());

        _reportService.GetAccountBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new SpentInAccountReport { AccountName = "Current" } }.ToAsyncEnumerable());

        // Act
        JsonElement byTag = await CallAsync("get_spending_breakdown", new { by = "Tag" });
        JsonElement byAccount = await CallAsync("get_spending_breakdown", new { by = "Account" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(byTag.GetProperty("note").GetString()).Contains("Never add them up");

            await Assert.That(byAccount.GetProperty("note").GetString())
                .Contains("transfers between the user's accounts");
        }
    }

    [Test]
    public async Task GetSpendingBreakdown_ByTag_PutsTheBiggestSpendingFirst()
    {
        // Arrange
        _reportService.GetCategoryBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new SpentInCategoryReport { Category = "Groceries", TotalOut = -300m },
                new SpentInCategoryReport { Category = "Takeaways", TotalOut = -450m },
                new SpentInCategoryReport { Category = "Salary", TotalIn = 2000m }
            }.ToAsyncEnumerable());

        // Act
        JsonElement breakdown = await CallAsync("get_spending_breakdown", new { by = "Tag" });

        // Assert
        List<string> names = breakdown.GetProperty("groups").EnumerateArray()
            .Select(x => x.GetProperty("name").GetString()!)
            .ToList();

        await Assert.That(names).IsEquivalentTo(["Takeaways", "Groceries", "Salary"], CollectionOrdering.Matching);
        await Assert.That(breakdown.GetProperty("link").GetString()).IsEqualTo("/Reports/tags");
    }

    [Test]
    public async Task GetSpendingBreakdown_WithManyGroups_ShowsFiftyAndSaysThereAreMore()
    {
        // Arrange
        IEnumerable<SpentInAccountReport> accounts = Enumerable.Range(1, 60)
            .Select(x => new SpentInAccountReport { AccountName = $"Account {x}", TotalOut = -x });

        _reportService.GetAccountBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(accounts.ToAsyncEnumerable());

        // Act
        JsonElement breakdown = await CallAsync("get_spending_breakdown", new { by = "Account" });

        // Assert
        await Assert.That(breakdown.GetProperty("groups").GetArrayLength()).IsEqualTo(50);
        await Assert.That(breakdown.GetProperty("moreThanShown").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task ComparePeriods_GivesTheChangeFromTheFirstToTheSecond()
    {
        // Arrange
        _reportService.GetSpentInTimePeriodReportAsync(
                Arg.Is<FilterTransactions>(x => x.FromDate!.Value.Year == 2025), Arg.Any<CancellationToken>())
            .Returns(new[] { new SpentInTimePeriodReport { TotalIn = 1000m, TotalOut = -400m } }.ToAsyncEnumerable());

        _reportService.GetSpentInTimePeriodReportAsync(
                Arg.Is<FilterTransactions>(x => x.FromDate!.Value.Year == 2026), Arg.Any<CancellationToken>())
            .Returns(new[] { new SpentInTimePeriodReport { TotalIn = 1100m, TotalOut = -550m } }.ToAsyncEnumerable());

        // Act
        JsonElement comparison = await CallAsync("compare_periods", new
        {
            firstFrom = "2025-01-01", firstTo = "2025-06-15", secondFrom = "2026-01-01", secondTo = "2026-06-15"
        });

        // Assert
        await Assert.That(comparison.GetProperty("moneyInChange").GetDecimal()).IsEqualTo(100m);
        await Assert.That(comparison.GetProperty("moneyOutChange").GetDecimal()).IsEqualTo(150m);
        // Both periods, from the first day of either to the last
        await Assert.That(comparison.GetProperty("link").GetString()).StartsWith("/Reports#from=");
    }
}
