using System.Text;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Infrastructure.Exports.Pdf;
using FinanceTracker.Infrastructure.Exports.Reports;
using FinanceTracker.Tests.Unit.Shared;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Exports;

public class OtherReportDocumentTests
{
    private static readonly DateOnly MadeOn = new(2026, 12, 8);

    [Test]
    [Arguments(ReportBreakdown.Trends)]
    [Arguments(ReportBreakdown.Compare)]
    [Arguments(ReportBreakdown.NeedsAndWants)]
    [Arguments(ReportBreakdown.Places)]
    [Arguments(ReportBreakdown.Calendar)]
    [Arguments(ReportBreakdown.Inflation)]
    public async Task GeneratePdf_EachReport_IsAPdf(ReportBreakdown breakdown)
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        byte[] pdf = new ReportDocument(Sample(breakdown)).GeneratePdf();

        // Assert
        await Assert.That(Encoding.ASCII.GetString(pdf, 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task GeneratePdf_NothingToShow_LaysOutOnOnePage()
    {
        // Arrange
        using CultureScope culture = new();

        List<ReportContent> empty =
        [
            Content(ReportBreakdown.Trends) with { Trends = new CategoryTrendsReport { AverageMonths = 3 } },
            Content(ReportBreakdown.Compare) with
            {
                Comparison = new CategoryComparison
                {
                    Month = Period(2026, 11),
                    Total = new CategoryComparisonRow { Category = "All spending", Spent = 0m, AgainstSpent = 0m }
                }
            },
            Content(ReportBreakdown.NeedsAndWants) with
            {
                Groups = new TagGroupReport { Split = Split(), HasGroupedTags = false }
            },
            Content(ReportBreakdown.Places) with { Places = new PlacesReport() },
            Content(ReportBreakdown.Inflation) with
            {
                Inflation = new InflationReport { From = new DateOnly(2026, 6, 1), To = new DateOnly(2026, 11, 30) }
            }
        ];

        // Act
        List<int> pages = empty.Select(static x => PageCount(new ReportDocument(x))).ToList();

        // Assert
        await Assert.That(pages).IsEquivalentTo([1, 1, 1, 1, 1]);
    }

    [Test]
    public async Task GeneratePdf_AYearOfDays_RunsOntoMorePages()
    {
        // Arrange
        using CultureScope culture = new();

        ReportContent report = Content(ReportBreakdown.Calendar) with
        {
            Calendar = Calendar(new DateOnly(2025, 12, 9), MadeOn)
        };

        // Act
        int pages = PageCount(new ReportDocument(report));

        // Assert
        await Assert.That(pages).IsGreaterThan(1);
    }

    [Test]
    public async Task Tint_MixesWithWhite()
    {
        using (Assert.Multiple())
        {
            await Assert.That(PdfTheme.Tint("#C62828", 1)).IsEqualTo("#C62828");
            await Assert.That(PdfTheme.Tint("#C62828", 0)).IsEqualTo("#FFFFFF");
            await Assert.That(PdfTheme.Tint("#000000", 0.5)).IsEqualTo("#808080");
        }
    }

    /// <summary>
    /// A report of <paramref name="breakdown"/> with made-up figures, placeholder names only.
    /// </summary>
    internal static ReportContent Sample(ReportBreakdown breakdown) => breakdown switch
    {
        ReportBreakdown.Trends => Content(breakdown) with { Trends = Trends() },
        ReportBreakdown.Compare => Content(breakdown) with { Comparison = Comparison() },
        ReportBreakdown.NeedsAndWants => Content(breakdown) with { Groups = Groups() },
        ReportBreakdown.Places => Content(breakdown) with { Places = Places() },
        ReportBreakdown.Inflation => Content(breakdown) with { Inflation = Inflation() },
        _ => Content(breakdown) with { Calendar = Calendar(new DateOnly(2026, 10, 1), MadeOn) }
    };

    private static ReportContent Content(ReportBreakdown breakdown) => new()
    {
        Breakdown = breakdown,
        From = new DateOnly(2026, 6, 1),
        To = new DateOnly(2026, 11, 30),
        Filters = ["Accounts: Main"],
        MadeOn = MadeOn
    };

    private static InflationReport Inflation() => new()
    {
        From = new DateOnly(2025, 12, 1),
        To = new DateOnly(2026, 11, 30),
        EarlierFrom = new DateOnly(2024, 12, 1),
        EarlierTo = new DateOnly(2025, 11, 30),
        MonthsCompared = 12,
        Bills = new InflationFigure { Before = 1200m, Now = 1260m },
        Places = new InflationFigure { Before = 480m, Now = 470m },
        BillPrices =
        [
            new InflationBill { Name = "Phone", Frequency = BillFrequency.Monthly, Before = 20m, Now = 22m },
            new InflationBill
            {
                Name = "Energy", Frequency = BillFrequency.Monthly, Before = 80m, Now = 83m, VariesWithUse = true
            }
        ],
        NewBills = [new InflationOtherBill { Name = "Gym", Frequency = BillFrequency.Monthly, Amount = 30m }],
        PlacePrices =
            [new InflationPlace { Name = "Corner Shop", Visits = 48, VisitsBefore = 52, Before = 10m, Now = 9.79m }]
    };

    private static List<ReportPeriod> Months() =>
        Enumerable.Range(6, 6).Select(static x => Period(2026, x)).ToList();

    private static ReportPeriod Period(int year, int month)
    {
        DateOnly start = new(year, month, 1);

        return new ReportPeriod { Year = year, MonthNumber = month, Start = start,
            End = start.AddMonths(1).AddDays(-1) };
    }

    private static CategoryTrendsReport Trends() => new()
    {
        Months = Months(),
        AverageMonths = 3,
        Categories = Enumerable.Range(1, 8).Select(static x => new CategoryTrendLine
        {
            Category = $"Category {x}",
            Spent = [100m, 120m, 90m, 110m, 105m, 100m + x * 20],
            Average = [null, null, null, 103m, 106m, 102m],
            Change = x * 20 - 2m,
            ChangePercent = x == 8 ? null : x * 20
        }).ToList()
    };

    private static CategoryComparison Comparison() => new()
    {
        Months = Months(),
        Month = Period(2026, 11),
        Against = Period(2026, 10),
        Total = new CategoryComparisonRow { Category = "All spending", Spent = 900m, AgainstSpent = 800m },
        Categories =
        [
            new CategoryComparisonRow { Category = "Groceries", Spent = 400m, AgainstSpent = 300m },
            new CategoryComparisonRow { Category = "Eating out", Spent = 100m, AgainstSpent = 150m },
            new CategoryComparisonRow { Category = "Holiday", Spent = 400m, AgainstSpent = 0m }
        ]
    };

    private static TagGroupSplit Split() => new() { Needs = 50, Wants = 30, Savings = 20 };

    private static TagGroupReport Groups() => new()
    {
        Split = Split(),
        HasGroupedTags = true,
        Months = Months().Select(static x => new TagGroupReportMonth
        {
            Year = x.Year,
            MonthNumber = x.MonthNumber,
            Start = x.Start,
            End = x.End,
            MoneyIn = 2000m,
            Needs = 1100m,
            Wants = 500m,
            Savings = 300m,
            Other = 50m
        }).ToList()
    };

    private static PlacesReport Places() => new()
    {
        Months = Months(),
        Places = Enumerable.Range(1, 40).Select(static x => new PlaceSummary
        {
            Name = $"Shop {x}",
            Visits = x,
            Spent = x * 12.5m,
            Average = 12.5m,
            LastVisit = new DateOnly(2026, 11, 1 + x % 28),
            BankNames = [$"SHOP {x}"]
        }).ToList()
    };

    private static SpendingCalendar Calendar(DateOnly from, DateOnly to)
    {
        List<SpendingDay> days = [];

        for (DateOnly day = from; day <= to; day = day.AddDays(1))
        {
            if (day.Day % 3 != 0)
            {
                days.Add(new SpendingDay { Date = day, Spent = day.Day * 4m, Payments = 1 + day.Day % 3 });
            }
        }

        return new SpendingCalendar
        {
            From = from,
            To = to,
            Today = to,
            Days = days,
            Paydays = [new DateOnly(2026, 10, 25), new DateOnly(2026, 11, 25)],
            NextPayday = new DateOnly(2026, 12, 25)
        };
    }

    private static int PageCount(IDocument document) =>
        document.GenerateImages(new ImageGenerationSettings { RasterDpi = 10 }).Count();
}
