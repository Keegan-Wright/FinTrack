using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Reports;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Reports;

/// <summary>
/// The inflation report, with today in July 2025, so July 2024 to June 2025 against the year before are the 12 full
/// months when no dates are chosen.
/// </summary>
public class InflationReportTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private const string PhonePayee = "PHONE CO";

    private static readonly DateTime Today = new(2025, 7, 15, 10, 0, 0, DateTimeKind.Utc);

    private int _transactions;

    [Test]
    public async Task GetInflationAsync_NoDates_ComparesTheLastTwelveFullMonths()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2023, 7, 1));

        // Act
        InflationReport report = await GetAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.CanCompare).IsTrue();
            await Assert.That(report.MonthsCompared).IsEqualTo(12);
            await Assert.That(report.From).IsEqualTo(new DateOnly(2024, 7, 1));
            await Assert.That(report.To).IsEqualTo(new DateOnly(2025, 6, 30));
            await Assert.That(report.EarlierFrom).IsEqualTo(new DateOnly(2023, 7, 1));
            await Assert.That(report.EarlierTo).IsEqualTo(new DateOnly(2024, 6, 30));
        }
    }

    [Test]
    public async Task GetInflationAsync_FifteenMonthsOfHistory_ComparesThree()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2024, 4, 2));

        // Act
        InflationReport report = await GetAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.MonthsCompared).IsEqualTo(3);
            await Assert.That(report.From).IsEqualTo(new DateOnly(2025, 4, 1));
            await Assert.That(report.EarlierFrom).IsEqualTo(new DateOnly(2024, 4, 1));
            await Assert.That(report.EarlierTo).IsEqualTo(new DateOnly(2024, 6, 30));
        }
    }

    [Test]
    public async Task GetInflationAsync_UnderThirteenMonths_HasNoFigures()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2024, 9, 1));

        // Act
        InflationReport report = await GetAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.CanCompare).IsFalse();
            await Assert.That(report.HistoryFrom).IsEqualTo(new DateOnly(2024, 9, 1));
            await Assert.That(report.Tags).IsNull();
        }
    }

    [Test]
    public async Task GetInflationAsync_ChosenDates_AreAgainstTheSameDatesAYearEarlier()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2023, 1, 1));
        FilterTransactions filters = new()
        {
            FromDate = new DateTime(2025, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2025, 3, 9, 12, 0, 0, DateTimeKind.Utc)
        };

        // Act
        InflationReport report = await GetAsync(filters);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.From).IsEqualTo(new DateOnly(2025, 2, 10));
            await Assert.That(report.To).IsEqualTo(new DateOnly(2025, 3, 9));
            await Assert.That(report.EarlierFrom).IsEqualTo(new DateOnly(2024, 2, 10));
            await Assert.That(report.EarlierTo).IsEqualTo(new DateOnly(2024, 3, 9));
            await Assert.That(report.MonthsCompared).IsNull();
        }
    }

    [Test]
    public async Task GetInflationAsync_EndAfterToday_StopsToday()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2023, 1, 1));
        FilterTransactions thisYear = new()
        {
            FromDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2025, 12, 31, 12, 0, 0, DateTimeKind.Utc)
        };

        // Act
        InflationReport report = await GetAsync(thisYear);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.To).IsEqualTo(new DateOnly(2025, 7, 15));
            await Assert.That(report.EarlierTo).IsEqualTo(new DateOnly(2024, 7, 15));
        }
    }

    [Test]
    public async Task GetInflationAsync_ASearchForSomethingNew_StillGoesByTheWholeHistory()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2023, 7, 1));
        await SpendAsync("BEAN CAFE", 3m, new DateOnly(2025, 5, 1));

        // Act
        InflationReport report = await GetAsync(new FilterTransactions { SearchTerm = "BEAN" });

        // Assert
        await Assert.That(report.MonthsCompared).IsEqualTo(12);
    }

    [Test]
    public async Task GetInflationAsync_DirectDebitFirstSeenLastMonth_FindsWhatItCostBefore()
    {
        // Arrange, the bank only gave its last payment, so its bill starts there and the rest aren't linked
        await SeedAccountAsync();
        await PayMonthlyAsync(PhonePayee, new DateOnly(2023, 7, 5), 20m, 12);
        await PayMonthlyAsync(PhonePayee, new DateOnly(2024, 7, 5), 22m, 11);
        await AddBillAsync("phone", 22m, new DateOnly(2025, 6, 5));
        string last = await SpendAsync(PhonePayee, 22m, new DateOnly(2025, 6, 5));
        await Scenario.Do(s => s.TransactionScenario.WithBillPayment(last, "phone"));

        // Act
        InflationReport report = await GetAsync();

        // Assert
        InflationBill phone = report.BillPrices.Single();

        using (Assert.Multiple())
        {
            await Assert.That(phone.Before).IsEqualTo(20m);
            await Assert.That(phone.Now).IsEqualTo(22m);
            await Assert.That(phone.ChangePercent).IsEqualTo(10m);
            await Assert.That(phone.VariesWithUse).IsFalse();
            await Assert.That(report.Bills!.Before).IsEqualTo(240m);
            await Assert.That(report.Bills!.Now).IsEqualTo(264m);
            await Assert.That(report.NewBills).IsEmpty();
            await Assert.That(report.PlacePrices).IsEmpty();
        }
    }

    [Test]
    public async Task GetInflationAsync_BillThatVaries_GoesByItsAveragePayment()
    {
        // Arrange
        await SeedAccountAsync();
        decimal[] before = [80m, 100m, 120m, 90m, 110m, 100m, 80m, 100m, 120m, 90m, 110m, 100m];
        await PayEachMonthAsync(PhonePayee, new DateOnly(2023, 7, 5), before);
        await PayEachMonthAsync(PhonePayee, new DateOnly(2024, 7, 5), [.. before.Select(static x => x + 10m)]);
        await AddBillAsync("energy", 110m, new DateOnly(2025, 7, 5));

        // Act
        InflationReport report = await GetAsync();

        // Assert
        InflationBill energy = report.BillPrices.Single();

        using (Assert.Multiple())
        {
            await Assert.That(energy.VariesWithUse).IsTrue();
            await Assert.That(energy.Before).IsEqualTo(100m);
            await Assert.That(energy.Now).IsEqualTo(110m);
        }
    }

    [Test]
    public async Task GetInflationAsync_BillsInOnlyOnePeriod_AreListedButNotCounted()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2023, 7, 1));
        await PayMonthlyAsync("NEW GYM", new DateOnly(2025, 1, 10), 30m, 6);
        await PayMonthlyAsync("OLD MAGAZINE", new DateOnly(2023, 8, 20), 6m, 8);
        await AddBillAsync("gym", 30m, new DateOnly(2025, 7, 10), "NEW GYM");
        await AddBillAsync("magazine", 6m, new DateOnly(2024, 4, 20), "OLD MAGAZINE");

        // Act
        InflationReport report = await GetAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Bills).IsNull();
            await Assert.That(report.NewBills.Select(static x => x.Name)).IsEquivalentTo(["gym"]);
            await Assert.That(report.EndedBills.Select(static x => x.Name)).IsEquivalentTo(["magazine"]);
        }
    }

    [Test]
    [Arguments(12, 1, 0)]
    [Arguments(11, 1, 0)]
    [Arguments(10, 0, 1)]
    public async Task GetInflationAsync_HandAddedBill_HasOnlyStoppedAfterTwoMissedPayments(int paidThisYear,
        int compared, int ended)
    {
        // Arrange, due on the 5th, with June the last month looked at
        await SeedAccountAsync();
        await PayMonthlyAsync(PhonePayee, new DateOnly(2023, 7, 5), 20m, 12 + paidThisYear);
        await AddBillAsync("phone", 20m, new DateOnly(2024, 7, 5).AddMonths(paidThisYear));

        // Act
        InflationReport report = await GetAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.BillPrices.Count).IsEqualTo(compared);
            await Assert.That(report.EndedBills.Count).IsEqualTo(ended);
        }
    }

    [Test]
    public async Task GetInflationAsync_Places_GoByTheAverageAVisit_NotHowOften()
    {
        // Arrange, twice as many visits at 10% more each, and one place not visited often enough
        await SeedAccountAsync();
        await PayMonthlyAsync("CORNER SHOP", new DateOnly(2023, 7, 3), 10m, 6);
        await PayMonthlyAsync("CORNER SHOP", new DateOnly(2024, 7, 3), 11m, 12);
        await PayMonthlyAsync("BEAN CAFE", new DateOnly(2023, 7, 3), 3m, 5);
        await PayMonthlyAsync("BEAN CAFE", new DateOnly(2024, 7, 3), 9m, 12);

        // Act
        InflationReport report = await GetAsync();

        // Assert
        InflationPlace shop = report.PlacePrices.Single();

        using (Assert.Multiple())
        {
            await Assert.That(shop.Name).IsEqualTo("Corner Shop");
            await Assert.That(shop.Visits).IsEqualTo(12);
            await Assert.That(shop.VisitsBefore).IsEqualTo(6);
            await Assert.That(report.Places!.Before).IsEqualTo(120m);
            await Assert.That(report.Places!.Now).IsEqualTo(132m);
            await Assert.That(report.Places!.ChangePercent).IsEqualTo(10m);
        }
    }

    [Test]
    public async Task GetInflationAsync_Tags_CountAllThatWasSpent_OnThoseInBothPeriods()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 40m, new DateOnly(2023, 7, 1), "Groceries", "Food");
        await SpendAsync("CORNER SHOP", 30m, new DateOnly(2024, 8, 1), "Groceries", "Food");
        await SpendAsync("CORNER SHOP", 30m, new DateOnly(2024, 9, 1), "Groceries");
        await SpendAsync("CINEMA", 12m, new DateOnly(2024, 9, 2), "Fun");

        // Act
        InflationReport report = await GetAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.TagSpending.Select(static x => (x.Tag, x.Before, x.Now))).IsEquivalentTo(
                [("Groceries", 40m, 60m), ("Food", 40m, 30m)]);

            await Assert.That(report.Tags!.Before).IsEqualTo(40m);
            await Assert.That(report.Tags!.Now).IsEqualTo(60m);
        }
    }

    [Test]
    public async Task GetInflationAsync_SomeoneElses_IsNotSeen()
    {
        // Arrange
        await SeedAccountAsync();
        await SpendAsync("CORNER SHOP", 5m, new DateOnly(2023, 7, 1));
        await Scenario.Do(s => s.UserScenario.WithUser("other"));

        // Act
        InflationReport report = await BuildSubject("other").GetInflationAsync(new FilterTransactions(),
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.CanCompare).IsFalse();
            await Assert.That(report.HistoryFrom).IsNull();
        }
    }

    private Task<InflationReport> GetAsync(FilterTransactions? filters = null) =>
        BuildSubject(Username).GetInflationAsync(filters ?? new FilterTransactions(), CancellationToken);

    private Task<TestingScenario> SeedAccountAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

    private Task<TestingScenario> AddBillAsync(string name, decimal amount, DateOnly startsOn,
        string payee = PhonePayee) =>
        Scenario.Do(s => s.BillScenario.WithBill(name, Username, "main", (userId, accountId) =>
            new Bill(userId, accountId, name, payee, BillFrequency.Monthly, amount, startsOn, BillSource.Manual)));

    private Task PayMonthlyAsync(string description, DateOnly first, decimal amount, int months) =>
        PayEachMonthAsync(description, first, Enumerable.Repeat(amount, months));

    private async Task PayEachMonthAsync(string description, DateOnly first, IEnumerable<decimal> amounts)
    {
        int month = 0;

        foreach (decimal amount in amounts)
        {
            await SpendAsync(description, amount, first.AddMonths(month));
            month++;
        }
    }

    /// <returns>The transaction's scenario name.</returns>
    private async Task<string> SpendAsync(string description, decimal amount, DateOnly day, params string[] tags)
    {
        string name = $"transaction-{_transactions++}";

        TransactionDetails details = new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Amount = -amount,
            Type = TransactionType.Debit,
            OccurredAt = day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc),
            Category = "PURCHASE",
            ProviderClassifications = [.. tags],
            IsPending = false,
            LabelledAsTransfer = false
        };

        await Scenario.Do(s => s.TransactionScenario.WithTransaction(name, "main", details));

        return name;
    }

    private ReportService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<ReportService>.Instance,
            new FixedTimeProvider(Today), new AccountScope(CurrentUserFor(username)));
}
