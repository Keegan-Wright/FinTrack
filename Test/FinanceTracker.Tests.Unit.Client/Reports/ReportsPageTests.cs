using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ReportsPage = FinanceTracker.Client.Pages.Reports;

namespace FinanceTracker.Tests.Unit.Client.Reports;

public class ReportsPageTests : ComponentTestBase
{
    private readonly IReportService _reportService = Substitute.For<IReportService>();
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly IClassificationService _classificationService = Substitute.For<IClassificationService>();
    private readonly ApplicationState _applicationState = new();

    public ReportsPageTests()
    {
        AddBunitPersistentComponentState();

        ITransactionsService transactionsService = Substitute.For<ITransactionsService>();
        transactionsService.GetAccountsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<TransactionAccountFilter>());
        transactionsService.GetProvidersForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<TransactionProviderFilter>());
        transactionsService.GetTypesForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<TransactionTypeFilter>());
        transactionsService.GetCategoriesForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<TransactionCategoryFilter>());
        transactionsService.GetTagsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<TransactionTagFilter>());
        IBillsService billsService = Substitute.For<IBillsService>();
        billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Bill>());
        IDebtsService debtsService = Substitute.For<IDebtsService>();
        debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());
        ISavingsGoalsService goalsService = Substitute.For<ISavingsGoalsService>();
        goalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SpentInTimePeriodReport>());
        _reportService.GetAccountBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SpentInAccountReport>());
        _reportService.GetCategoryBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new[]
            {
                new SpentInCategoryReport { Category = "Groceries", TotalOut = -40m, TotalTransactions = 2 }
            }.ToAsyncEnumerable());

        Services.AddSingleton(_reportService);
        Services.AddSingleton(_exportsService);
        Services.AddSingleton(_classificationService);
        Services.AddScoped<FluentValidation.IValidator<TagGroupSplit>,
            FinanceTracker.Contracts.Validation.TagGroupSplitValidator>();
        Services.AddSingleton(transactionsService);
        Services.AddSingleton(billsService);
        Services.AddSingleton(debtsService);
        Services.AddSingleton(goalsService);
        Services.AddSingleton<TimeProvider>(
            new FixedTimeProvider(new DateTime(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc)));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Link_WithFilters_OpensWithThemApplied()
    {
        // Arrange
        Services.GetRequiredService<NavigationManager>().NavigateTo("/Reports/tags#from=2026-05-01&tag=Groceries");

        // Act
        RenderPage("tags");

        // Assert
        FilterTransactions filter = _reportService.ReceivedCalls().Single().GetArguments()
            .OfType<FilterTransactions>().Single();
        await Assert.That(filter.Tags!).IsEquivalentTo(["Groceries"]);
        await Assert.That(filter.FromDate).IsEqualTo(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Test]
    public async Task ExportPdf_SavesTheBreakdownShown()
    {
        // Arrange
        IRenderedComponent<ReportsPage> cut = RenderPage("tags");

        // Act
        await cut.InvokeAsync(() => ExportButton(cut).Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));
        JSRuntimeInvocation saved = JSInterop.Invocations.Single(static x => x.Identifier == "ftDownloadFile");
        using (Assert.Multiple())
        {
            await _exportsService.Received(1).WriteReportAsync(
                Arg.Is<ExportReport>(static x => x.Breakdown == ReportBreakdown.ByTag), Arg.Any<Stream>(),
                Arg.Any<CancellationToken>());
            await Assert.That(saved.Arguments[0]).IsEqualTo("fintrack-report-by-tag-2026-11-04.pdf");
            await Assert.That(saved.Arguments[1]).IsEqualTo("application/pdf");
        }
    }

    [Test]
    public async Task ExportPdf_NothingToShow_CantBePressed()
    {
        // Arrange: nothing over time
        IRenderedComponent<ReportsPage> cut = RenderPage(null);
        cut.WaitForState(() => cut.Markup.Contains("No transactions match these filters"));

        // Assert
        await Assert.That(ExportButton(cut).HasAttribute("disabled")).IsTrue();
    }

    [Test]
    public async Task ExportPdf_WhenItFails_SaysSo()
    {
        // Arrange
        _exportsService.WriteReportAsync(Arg.Any<ExportReport>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("The server didn't answer"));
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<ReportsPage> cut = RenderPage("tags");

        // Act
        await cut.InvokeAsync(() => ExportButton(cut).Click());

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("Couldn't export your report, try again"));
        await Assert.That(JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile")).IsFalse();
    }

    [Test]
    public async Task NeedsAndWants_ShowsTheLatestMonthAgainstTheSplit_WithNoPdf()
    {
        // Arrange
        GroupsReturn(Report(hasGroupedTags: true, Month(2026, 10, moneyIn: 2000m, needs: 1100m, wants: 500m,
            savings: 300m, other: 50m)));

        // Act
        IRenderedComponent<ReportsPage> cut = RenderPage("groups");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("October 2026");
            await Assert.That(cut.Markup).Contains("Shares of money in, against your 50/30/20");
            await Assert.That(cut.Markup).Contains("55% of money in, aiming for 50%");
            await Assert.That(cut.Markup).Contains("25% of money in, aiming for 30%");
            await Assert.That(cut.Markup).Contains("15% of money in, aiming for 20%");
            await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Export PDF")).IsFalse();
            await Assert.That(cut.Find(".mud-tab-active").TextContent.Trim()).IsEqualTo("Needs and wants");
        }
    }

    [Test]
    public async Task NeedsAndWants_NoTagsGrouped_PointsToTheTagsPage()
    {
        // Arrange
        GroupsReturn(Report(hasGroupedTags: false, Month(2026, 10, moneyIn: 2000m, other: 300m)));

        // Act
        IRenderedComponent<ReportsPage> cut = RenderPage("groups");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("None of your tags are in a group yet.");
            await Assert.That(cut.Find("a[href='/Classifications']").TextContent.Trim()).IsEqualTo("Group your tags");
        }
    }

    [Test]
    public async Task NeedsAndWants_NothingMatches_SaysSo()
    {
        // Arrange
        GroupsReturn(Report(hasGroupedTags: true));

        // Act
        IRenderedComponent<ReportsPage> cut = RenderPage("groups");

        // Assert
        await Assert.That(cut.Markup).Contains("No transactions match these filters");
    }

    [Test]
    public async Task NeedsAndWants_YourSplit_SavesItAndShowsTheViewAgainstIt()
    {
        // Arrange
        GroupsReturn(Report(hasGroupedTags: true, Month(2026, 10, moneyIn: 2000m, needs: 1000m)));
        _classificationService.ChangeTagGroupSplitAsync(Arg.Any<TagGroupSplit>(), Arg.Any<CancellationToken>())
            .Returns(new TagGroupSplit { Needs = 60, Wants = 20, Savings = 20 });
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<ReportsPage> cut = RenderPage("groups");

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Your split")
            .Click());
        dialogs.WaitForElements(".mud-dialog input");
        dialogs.FindAll(".mud-dialog .mud-input-control")
            .Single(static x => x.QuerySelector("label")?.TextContent.Trim() == "Needs")
            .QuerySelector("input")!.Input("60");
        dialogs.FindAll(".mud-dialog .mud-input-control")
            .Single(static x => x.QuerySelector("label")?.TextContent.Trim() == "Wants")
            .QuerySelector("input")!.Input("20");
        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .Click());
        cut.WaitForState(() => cut.Markup.Contains("against your 60/20/20"));

        // Assert
        using (Assert.Multiple())
        {
            await _classificationService.Received(1).ChangeTagGroupSplitAsync(
                Arg.Is<TagGroupSplit>(static x => x.Needs == 60 && x.Wants == 20 && x.Savings == 20),
                Arg.Any<CancellationToken>());
            await Assert.That(cut.Markup).Contains("50% of money in, aiming for 60%");
        }
    }

    [Test]
    public async Task Tabs_GoToEachViewsAddress()
    {
        // Arrange
        IRenderedComponent<ReportsPage> cut = RenderPage("tags");
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();

        // Act
        await cut.InvokeAsync(() => cut.FindAll(".mud-tab").Single(static x => x.TextContent.Trim() == "Needs and wants")
            .Click());

        // Assert
        await Assert.That(navigation.Uri).EndsWith("/Reports/groups");
    }

    [Test]
    public async Task Trends_ListsEachCategoryAgainstItsAverage_AndChartsTheFirst()
    {
        // Arrange
        _reportService.GetCategoryTrendsAsync(Arg.Any<TrendCategories>(), Arg.Any<CancellationToken>())
            .Returns(new CategoryTrendsReport
            {
                AverageMonths = 3,
                Months = [.. Enumerable.Range(0, 12).Select(static x => Period(new DateOnly(2025, 11, 1).AddMonths(x)))],
                Categories =
                [
                    TrendLine("Eating out", 180m, 130m, 38),
                    TrendLine("Groceries", 300m, 320m, -6)
                ]
            });

        // Act
        IRenderedComponent<ReportsPage> cut = RenderPage("trends");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("October 2026 against average");
            await Assert.That(cut.Markup).Contains("38% above average");
            await Assert.That(cut.Markup).Contains("6% below average");
            await Assert.That(cut.Find(".ft-list__row--selected").TextContent).Contains("Eating out");
            await Assert.That(cut.Find(".mud-tab-active").TextContent.Trim()).IsEqualTo("Trends");
            await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Export PDF")).IsFalse();
        }
    }

    [Test]
    public async Task Trends_AnotherAverage_ReloadsWithIt()
    {
        // Arrange
        _reportService.GetCategoryTrendsAsync(Arg.Any<TrendCategories>(), Arg.Any<CancellationToken>())
            .Returns(call => new CategoryTrendsReport
            {
                AverageMonths = call.Arg<TrendCategories>().AverageMonths,
                Months = [Period(new DateOnly(2026, 9, 1)), Period(new DateOnly(2026, 10, 1))],
                Categories = [TrendLine("Groceries", 300m, 320m, -6, 2)]
            });
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<ReportsPage> cut = RenderPage("trends");

        // Act
        await cut.FindAll(".mud-input-control")
            .Single(static x => x.QuerySelector("label")?.TextContent.Trim() == "Average over")
            .MouseDownAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .First(static x => x.TextContent.Trim() == "12 months")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        // Assert
        using (Assert.Multiple())
        {
            await _reportService.Received(1).GetCategoryTrendsAsync(
                Arg.Is<TrendCategories>(static x => x.AverageMonths == 12), Arg.Any<CancellationToken>());
            await Assert.That(cut.Markup).Contains("Furthest from the average of the 12 months before first");
        }
    }

    [Test]
    [Arguments(1, "Your dates only cover one month. Choose dates that cover two or more to see trends.")]
    [Arguments(2, "No spending matches these filters.")]
    public async Task Trends_NothingToShow_SaysWhy(int months, string expected)
    {
        // Arrange
        _reportService.GetCategoryTrendsAsync(Arg.Any<TrendCategories>(), Arg.Any<CancellationToken>())
            .Returns(new CategoryTrendsReport
            {
                AverageMonths = 3,
                Months = [.. Enumerable.Range(0, months).Select(static x => Period(new DateOnly(2026, 9, 1).AddMonths(x)))]
            });

        // Act
        IRenderedComponent<ReportsPage> cut = RenderPage("trends");

        // Assert
        await Assert.That(cut.Markup).Contains(expected);
    }

    [Test]
    public async Task Compare_DatesCoverOneMonth_SaysSo()
    {
        // Arrange
        _reportService.GetCategoryComparisonAsync(Arg.Any<CompareCategories>(), Arg.Any<CancellationToken>())
            .Returns(new CategoryComparison
            {
                Months = [Period(new DateOnly(2026, 10, 1))],
                Month = Period(new DateOnly(2026, 10, 1)),
                Total = new CategoryComparisonRow { Category = "Total", Spent = 500m, AgainstSpent = 0m }
            });

        // Act
        IRenderedComponent<ReportsPage> cut = RenderPage("compare");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Your dates only cover one month.");
            await Assert.That(cut.FindAll("label").Any(static x => x.TextContent.Trim() == "Against")).IsFalse();
        }
    }

    [Test]
    public async Task Compare_ShowsTheTotalThenEachCategory_AndAnotherMonthCanBeChosen()
    {
        // Arrange
        using CultureScope culture = new();
        _reportService.GetCategoryComparisonAsync(Arg.Any<CompareCategories>(), Arg.Any<CancellationToken>())
            .Returns(new CategoryComparison
            {
                Months = [.. Enumerable.Range(0, 24).Select(static x => Period(new DateOnly(2026, 10, 1).AddMonths(-x)))],
                Month = Period(new DateOnly(2026, 10, 1)),
                Against = Period(new DateOnly(2026, 9, 1)),
                Total = new CategoryComparisonRow { Category = "Total", Spent = 500m, AgainstSpent = 400m },
                Categories = [new CategoryComparisonRow { Category = "Groceries", Spent = 120m, AgainstSpent = 90m }]
            });
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<ReportsPage> cut = RenderPage("compare");

        // Act
        string[] rows = [.. cut.FindAll(".ft-list__row .ft-list__main .mud-typography-body2")
            .Select(static x => x.TextContent.Trim())];
        await cut.FindAll(".mud-input-control")
            .Single(static x => x.QuerySelector("label")?.TextContent.Trim() == "Against")
            .MouseDownAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .First(static x => x.TextContent.Trim() == "October 2025")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("October 2026 against September 2026");
            await Assert.That(rows).IsEquivalentTo(["Total", "Groceries"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(cut.Markup).Contains("£30.00 more, up 33%");
            await _reportService.Received(1).GetCategoryComparisonAsync(
                Arg.Is<CompareCategories>(static x => x.Month == new DateOnly(2026, 10, 1)
                                                      && x.AgainstMonth == new DateOnly(2025, 10, 1)),
                Arg.Any<CancellationToken>());
        }
    }

    private static ReportPeriod Period(DateOnly month) => new()
    {
        Year = month.Year,
        MonthNumber = month.Month,
        Start = month,
        End = month.AddMonths(1).AddDays(-1)
    };

    private static CategoryTrendLine TrendLine(string category, decimal spent, decimal average, int percent,
        int months = 12) => new()
    {
        Category = category,
        Spent = [.. Enumerable.Repeat(average, months - 1), spent],
        Average = [null, .. Enumerable.Repeat<decimal?>(average, months - 1)],
        Change = spent - average,
        ChangePercent = percent
    };

    private void GroupsReturn(TagGroupReport report) =>
        _reportService.GetTagGroupReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(report);

    private static TagGroupReport Report(bool hasGroupedTags, params TagGroupReportMonth[] months) => new()
    {
        Split = new TagGroupSplit { Needs = 50, Wants = 30, Savings = 20 },
        HasGroupedTags = hasGroupedTags,
        Months = months
    };

    private static TagGroupReportMonth Month(int year, int month, decimal moneyIn = 0m, decimal needs = 0m,
        decimal wants = 0m, decimal savings = 0m, decimal other = 0m) => new()
    {
        Year = year,
        MonthNumber = month,
        Start = new DateOnly(year, month, 1),
        End = new DateOnly(year, month, DateTime.DaysInMonth(year, month)),
        MoneyIn = moneyIn,
        Needs = needs,
        Wants = wants,
        Savings = savings,
        Other = other
    };

    private IRenderedComponent<ReportsPage> RenderPage(string? breakdown)
    {
        IRenderedComponent<ReportsPage> cut = Render<ReportsPage>(p => p
            .Add(x => x.BreakdownSlug, breakdown)
            .AddCascadingValue(_applicationState));
        cut.WaitForState(() => !cut.Markup.Contains("mud-progress"));
        return cut;
    }

    private static AngleSharp.Dom.IElement ExportButton(IRenderedComponent<ReportsPage> cut) =>
        cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Export PDF");
}
