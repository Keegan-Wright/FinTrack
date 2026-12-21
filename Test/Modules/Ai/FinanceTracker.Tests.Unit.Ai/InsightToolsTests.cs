using System.Text.Json;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Ai;

public class InsightToolsTests : AiToolTestBase
{
    private static readonly AccountInfo Current = Account("Current", "Example Bank");

    private readonly IReportService _reportService = Substitute.For<IReportService>();

    public InsightToolsTests()
    {
        Services.AddSingleton(_reportService);
        HasAccounts(Current);
    }

    [Test]
    public async Task GetTrends_GivesTheLatestMonthAgainstTheAverageAsked()
    {
        // Arrange
        _reportService.GetCategoryTrendsAsync(Arg.Any<TrendCategories>(), Arg.Any<CancellationToken>())
            .Returns(call => new CategoryTrendsReport
            {
                AverageMonths = call.Arg<TrendCategories>().AverageMonths,
                Months = [Period(2026, 4), Period(2026, 5)],
                Categories =
                [
                    new CategoryTrendLine
                    {
                        Category = "Eating out", Spent = [100m, 180m], Average = [null, 130m], Change = 50m,
                        ChangePercent = 38
                    }
                ]
            });

        // Act
        JsonElement trends = await CallAsync("get_trends",
            new { averageMonths = 6, accountIds = new[] { Current.Id } });

        // Assert
        JsonElement line = trends.GetProperty("categories")[0];

        using (Assert.Multiple())
        {
            await _reportService.Received(1).GetCategoryTrendsAsync(
                Arg.Is<TrendCategories>(x => x.AverageMonths == 6 && x.Filters.AccountIds!.Single() == Current.Id),
                Arg.Any<CancellationToken>());

            await Assert.That(trends.GetProperty("month").GetString()).IsEqualTo("2026-05");
            await Assert.That(line.GetProperty("spent").GetDecimal()).IsEqualTo(180m);
            await Assert.That(line.GetProperty("average").GetDecimal()).IsEqualTo(130m);
            await Assert.That(line.GetProperty("changePercent").GetInt32()).IsEqualTo(38);
            await Assert.That(trends.GetProperty("link").GetString()).StartsWith("/Reports/trends");
        }
    }

    [Test]
    [Arguments(0)]
    [Arguments(13)]
    public async Task GetTrends_AverageOutOfRange_IsRefused(int months)
    {
        // Act
        JsonElement refusal = await CallAsync("get_trends", new { averageMonths = months });

        // Assert
        await _reportService.DidNotReceiveWithAnyArgs().GetCategoryTrendsAsync(null!, CancellationToken.None);
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("1 to 12 months");
    }

    [Test]
    public async Task GetTrends_OneMonth_SaysThereAreNone()
    {
        // Arrange
        _reportService.GetCategoryTrendsAsync(Arg.Any<TrendCategories>(), Arg.Any<CancellationToken>())
            .Returns(new CategoryTrendsReport { AverageMonths = 3, Months = [Period(2026, 5)] });

        // Act
        JsonElement trends = await CallAsync("get_trends", new { from = "2026-05-01", to = "2026-05-31" });

        // Assert
        await Assert.That(trends.GetProperty("note").GetString()).Contains("no trends");
    }

    [Test]
    public async Task CompareCategories_GivesBothMonthsAndAllSpending()
    {
        // Arrange
        _reportService.GetCategoryComparisonAsync(Arg.Any<CompareCategories>(), Arg.Any<CancellationToken>())
            .Returns(new CategoryComparison
            {
                Month = Period(2026, 5),
                Against = Period(2026, 3),
                Total = new CategoryComparisonRow { Category = "All spending", Spent = 900m, AgainstSpent = 800m },
                Categories = [new CategoryComparisonRow { Category = "Groceries", Spent = 400m, AgainstSpent = 300m }]
            });

        // Act
        JsonElement comparison = await CallAsync("compare_categories",
            new { month = "2026-05-10", againstMonth = "2026-03-02" });

        // Assert
        using (Assert.Multiple())
        {
            await _reportService.Received(1).GetCategoryComparisonAsync(
                Arg.Is<CompareCategories>(static x =>
                    x.Month == new DateOnly(2026, 5, 10) && x.AgainstMonth == new DateOnly(2026, 3, 2) &&
                    x.Filters.ToDate!.Value.Date == new DateTime(2026, 5, 31)),
                Arg.Any<CancellationToken>());

            await Assert.That(comparison.GetProperty("month").GetString()).IsEqualTo("2026-05");
            await Assert.That(comparison.GetProperty("against").GetString()).IsEqualTo("2026-03");
            await Assert.That(comparison.GetProperty("total").GetProperty("change").GetDecimal()).IsEqualTo(100m);

            await Assert.That(comparison.GetProperty("categories")[0].GetProperty("changePercent").GetInt32())
                .IsEqualTo(33);
        }
    }

    [Test]
    public async Task CompareCategories_TheSameMonthTwice_IsRefused()
    {
        // Act
        JsonElement refusal = await CallAsync("compare_categories",
            new { month = "2026-05-01", againstMonth = "2026-05-20" });

        // Assert
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("same month");
    }

    [Test]
    public async Task GetNeedsAndWants_GivesSharesNewestFirstAgainstTheSplit()
    {
        // Arrange
        _reportService.GetTagGroupReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new TagGroupReport
            {
                Split = new TagGroupSplit { Needs = 50, Wants = 30, Savings = 20 },
                HasGroupedTags = true,
                Months = [GroupMonth(2026, 4, 1000m), GroupMonth(2026, 5, 1100m)]
            });

        // Act
        JsonElement groups = await CallAsync("get_needs_and_wants");

        // Assert
        JsonElement latest = groups.GetProperty("months")[0];

        using (Assert.Multiple())
        {
            await Assert.That(groups.GetProperty("needsAim").GetInt32()).IsEqualTo(50);
            await Assert.That(latest.GetProperty("month").GetString()).IsEqualTo("2026-05");
            await Assert.That(latest.GetProperty("needs").GetDecimal()).IsEqualTo(1100m);
            await Assert.That(latest.GetProperty("needsShare").GetInt32()).IsEqualTo(55);

            await Assert.That(groups.TryGetProperty("note", out JsonElement note) &&
                              note.ValueKind != JsonValueKind.Null).IsFalse();
        }
    }

    [Test]
    public async Task GetNeedsAndWants_NoGroupedTags_SaysWhereToGroupThem()
    {
        // Arrange
        _reportService.GetTagGroupReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new TagGroupReport
            {
                Split = new TagGroupSplit { Needs = 50, Wants = 30, Savings = 20 },
                HasGroupedTags = false
            });

        // Act
        JsonElement groups = await CallAsync("get_needs_and_wants");

        // Assert
        await Assert.That(groups.GetProperty("note").GetString()).Contains("group their tags");
    }

    [Test]
    public async Task GetPlaces_NarrowedToAName_MatchesWhatTheBankCallsItToo()
    {
        // Arrange
        _reportService.GetPlacesAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new PlacesReport
            {
                Places =
                [
                    Place("Corner Shop", "CRNR SHOP LTD", 48m),
                    Place("Bean Cafe", "SQ *BEAN CAFE", 12m)
                ]
            });

        // Act
        JsonElement places = await CallAsync("get_places", new { name = "crnr" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(places.GetProperty("places").EnumerateArray()
                    .Select(static x => x.GetProperty("name").GetString()!))
                .IsEquivalentTo(["Corner Shop"]);

            await Assert.That(places.GetProperty("places")[0].GetProperty("aVisit").GetDecimal()).IsEqualTo(4m);
        }
    }

    [Test]
    public async Task GetDailySpending_LastMonthByDefault_ListsOnlyDaysWithSpending()
    {
        // Arrange
        _reportService.GetSpendingCalendarAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new SpendingCalendar
            {
                From = new DateOnly(2026, 5, 16),
                To = new DateOnly(2026, 6, 15),
                Days =
                [
                    new SpendingDay { Date = new DateOnly(2026, 6, 1), Spent = 20m, Payments = 2 },
                    new SpendingDay { Date = new DateOnly(2026, 6, 2), Spent = 0m, Payments = 0 },
                    new SpendingDay { Date = new DateOnly(2026, 5, 20), Spent = 5m, Payments = 1 }
                ],
                Paydays = [new DateOnly(2026, 5, 25), new DateOnly(2026, 4, 25)],
                NextPayday = new DateOnly(2026, 6, 25)
            });

        // Act
        JsonElement spending = await CallAsync("get_daily_spending");

        // Assert
        using (Assert.Multiple())
        {
            await _reportService.Received(1).GetSpendingCalendarAsync(
                Arg.Is<FilterTransactions>(static x =>
                    x.FromDate == new DateTime(2026, 5, 16, 0, 0, 0, DateTimeKind.Utc)),
                Arg.Any<CancellationToken>());

            await Assert.That(spending.GetProperty("days").EnumerateArray()
                    .Select(static x => x.GetProperty("date").GetString()!))
                .IsEquivalentTo(["2026-05-20", "2026-06-01"], CollectionOrdering.Matching);

            await Assert.That(spending.GetProperty("spent").GetDecimal()).IsEqualTo(25m);

            await Assert.That(spending.GetProperty("paydays").EnumerateArray()
                    .Select(static x => x.GetString()!))
                .IsEquivalentTo(["2026-05-25"]);
        }
    }

    [Test]
    public async Task GetDailySpending_MoreThan92Days_IsRefused()
    {
        // Act
        JsonElement refusal = await CallAsync("get_daily_spending", new { from = "2026-01-01", to = "2026-06-01" });

        // Assert
        await _reportService.DidNotReceiveWithAnyArgs().GetSpendingCalendarAsync(null!, CancellationToken.None);
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("more than 92 days");
    }

    [Test]
    public async Task GetInflation_GivesEachHeadlineApartWithTheRowsBehindThem()
    {
        // Arrange
        _reportService.GetInflationAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new InflationReport
            {
                From = new DateOnly(2025, 6, 1),
                To = new DateOnly(2026, 5, 31),
                EarlierFrom = new DateOnly(2024, 6, 1),
                EarlierTo = new DateOnly(2025, 5, 31),
                HistoryFrom = new DateOnly(2024, 1, 3),
                MonthsCompared = 12,
                Bills = new InflationFigure { Before = 1200m, Now = 1260m },
                Places = new InflationFigure { Before = 300m, Now = 297m },
                BillPrices =
                [
                    new InflationBill
                    {
                        Name = "Streaming", Frequency = BillFrequency.Monthly, Before = 10.99m, Now = 12.99m
                    }
                ],
                NewBills = [new InflationOtherBill { Name = "Gym", Frequency = BillFrequency.Monthly, Amount = 30m }]
            });

        // Act
        JsonElement inflation = await CallAsync("get_inflation", new { });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(inflation.GetProperty("bills").GetProperty("changePercent").GetDecimal())
                .IsEqualTo(5m);

            await Assert.That(inflation.GetProperty("places").GetProperty("changePercent").GetDecimal())
                .IsEqualTo(-1m);

            await Assert.That(inflation.TryGetProperty("tags", out _)).IsFalse();

            await Assert.That(inflation.GetProperty("billPrices")[0].GetProperty("now").GetDecimal())
                .IsEqualTo(12.99m);

            await Assert.That(inflation.GetProperty("newBills")[0].GetProperty("name").GetString()).IsEqualTo("Gym");
            await Assert.That(inflation.GetProperty("note").GetString()).Contains("not a price index");
            await Assert.That(inflation.GetProperty("link").GetString()).Contains("/Reports/inflation");
        }
    }

    [Test]
    public async Task GetInflation_NotAYearOfHistory_SaysThereIsNothingToCompare()
    {
        // Arrange
        using CultureScope culture = new();

        _reportService.GetInflationAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new InflationReport
            {
                From = new DateOnly(2026, 5, 1),
                To = new DateOnly(2026, 5, 31),
                HistoryFrom = new DateOnly(2026, 2, 10),
                MonthsCompared = 1
            });

        // Act
        JsonElement inflation = await CallAsync("get_inflation", new { });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(inflation.GetProperty("note").GetString()).Contains("start on 10 Feb 2026");
            await Assert.That(inflation.GetProperty("note").GetString()).Contains("nothing to compare");
        }
    }

    [Test]
    public async Task GetInflation_DatesBackwards_IsRefused()
    {
        // Act
        JsonElement refusal = await CallAsync("get_inflation", new { from = "2026-06-01", to = "2026-01-01" });

        // Assert
        await _reportService.DidNotReceiveWithAnyArgs().GetInflationAsync(null!, CancellationToken.None);
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("before the first");
    }

    private static ReportPeriod Period(int year, int month)
    {
        DateOnly start = new(year, month, 1);

        return new ReportPeriod
        {
            Year = year, MonthNumber = month, Start = start, End = start.AddMonths(1).AddDays(-1)
        };
    }

    private static TagGroupReportMonth GroupMonth(int year, int month, decimal needs)
    {
        DateOnly start = new(year, month, 1);

        return new TagGroupReportMonth
        {
            Year = year, MonthNumber = month, Start = start, End = start.AddMonths(1).AddDays(-1), MoneyIn = 2000m,
            Needs = needs, Wants = 500m, Savings = 300m, Other = 50m
        };
    }

    private static PlaceSummary Place(string name, string bankName, decimal spent) => new()
    {
        Name = name,
        Visits = 12,
        Spent = spent,
        Average = spent / 12,
        LastVisit = new DateOnly(2026, 6, 1),
        BankNames = [bankName]
    };
}
