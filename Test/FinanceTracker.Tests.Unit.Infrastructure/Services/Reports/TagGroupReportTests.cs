using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Reports;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Reports;

public class TagGroupReportTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime January15 = new(2025, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime January20 = new(2025, 1, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime March3 = new(2025, 3, 3, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task GetTagGroupReportAsync_AddsUpEachGroupAndMoneyIn()
    {
        // Arrange
        await SeedTagsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("pay", "main", Transaction(2000m, January15)))
            .Do(s => s.TransactionScenario.WithTransaction("rent", "main", Transaction(-800m, January15)))
            .Do(s => s.TransactionScenario.WithCustomClassification("rent", "need"))
            .Do(s => s.TransactionScenario.WithTransaction("pizza", "main", Transaction(-30m, January20)))
            .Do(s => s.TransactionScenario.WithCustomClassification("pizza", "want"))
            .Do(s => s.TransactionScenario.WithTransaction("parking", "main", Transaction(-5m, January20)));

        // Act
        TagGroupReport report =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert
        TagGroupReportMonth january = report.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(report.HasGroupedTags).IsTrue();
            await Assert.That((january.Year, january.MonthNumber)).IsEqualTo((2025, 1));
            await Assert.That(january.MoneyIn).IsEqualTo(2000m);
            await Assert.That(january.Needs).IsEqualTo(800m);
            await Assert.That(january.Wants).IsEqualTo(30m);
            await Assert.That(january.Savings).IsEqualTo(0m);
            await Assert.That(january.Other).IsEqualTo(5m);
        }
    }

    [Test]
    public async Task GetTagGroupReportAsync_ATransferIntoSavings_CountsTowardsSavingsOnly()
    {
        // Arrange
        await SeedTagsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("to-savings", "main", Transaction(-300m, January15)))
            .Do(s => s.TransactionScenario.WithCustomClassification("to-savings", "savings"))
            .Do(s => s.TransactionScenario.WithTransfer("to-savings"))
            .Do(s => s.TransactionScenario.WithTransaction("to-joint", "main", Transaction(-500m, January15)))
            .Do(s => s.TransactionScenario.WithCustomClassification("to-joint", "need"))
            .Do(s => s.TransactionScenario.WithTransfer("to-joint"))
            .Do(s => s.TransactionScenario.WithTransaction("between", "main", Transaction(-50m, January15)))
            .Do(s => s.TransactionScenario.WithTransfer("between"))
            .Do(s => s.TransactionScenario.WithTransaction("from-savings", "main", Transaction(100m, January20)))
            .Do(s => s.TransactionScenario.WithTransfer("from-savings"));

        // Act
        TagGroupReport report =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert, moving money between their own accounts isn't spending or money in
        TagGroupReportMonth january = report.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(january.Savings).IsEqualTo(300m);
            await Assert.That(january.Needs).IsEqualTo(0m);
            await Assert.That(january.Other).IsEqualTo(0m);
            await Assert.That(january.MoneyIn).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetTagGroupReportAsync_ASplitTransaction_CountsEachPartByItsTag()
    {
        // Arrange
        await SeedTagsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                Transaction(-100m, January15) with { IsPending = false }))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "want"));

        await SplitAsync("shop", (-60m, "need"), (-25m, "want"), (-15m, null));

        // Act
        TagGroupReport report =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert, the whole transaction's own tag doesn't count once it's split
        TagGroupReportMonth january = report.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(january.Needs).IsEqualTo(60m);
            await Assert.That(january.Wants).IsEqualTo(25m);
            await Assert.That(january.Other).IsEqualTo(15m);
        }
    }

    [Test]
    public async Task GetTagGroupReportAsync_TagsInTwoGroups_CountsOnceInTheFirstOfNeedWantAndSavings()
    {
        // Arrange
        await SeedTagsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", Transaction(-40m, January15)))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "want"))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "need"));

        // Act
        TagGroupReport report =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert
        TagGroupReportMonth january = report.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(january.Needs).IsEqualTo(40m);
            await Assert.That(january.Wants).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetTagGroupReportAsync_MoneyBackWithAGroupedTag_IsTakenOffButNeverBelowNothing()
    {
        // Arrange
        await SeedTagsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", Transaction(-40m, January15)))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "need"))
            .Do(s => s.TransactionScenario.WithTransaction("refund", "main", Transaction(10m, January20)))
            .Do(s => s.TransactionScenario.WithCustomClassification("refund", "need"))
            .Do(s => s.TransactionScenario.WithTransaction("big-refund", "main", Transaction(25m, January20)))
            .Do(s => s.TransactionScenario.WithCustomClassification("big-refund", "want"));

        // Act
        TagGroupReport report =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert
        TagGroupReportMonth january = report.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(january.Needs).IsEqualTo(30m);
            await Assert.That(january.Wants).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetTagGroupReportAsync_FillsTheMonthsBetween_OldestFirst()
    {
        // Arrange
        await SeedTagsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("january", "main", Transaction(-10m, January15)))
            .Do(s => s.TransactionScenario.WithTransaction("march", "main", Transaction(-20m, March3)));

        // Act
        TagGroupReport report =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Months.Select(static x => (x.MonthNumber, x.Other)))
                .IsEquivalentTo([(1, 10m), (2, 0m), (3, 20m)], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(report.Months[1].Start).IsEqualTo(new DateOnly(2025, 2, 1));
        }
    }

    [Test]
    public async Task GetTagGroupReportAsync_NoTagsInAGroup_SaysSo()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.ClassificationScenario.WithClassification("holiday", Username, "Holiday"))
            .Do(s => s.TransactionScenario.WithTransaction("flights", "main", Transaction(-200m, January15)))
            .Do(s => s.TransactionScenario.WithCustomClassification("flights", "holiday"));

        // Act
        TagGroupReport report =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.HasGroupedTags).IsFalse();
            await Assert.That(report.Months.Single().Other).IsEqualTo(200m);
        }
    }

    [Test]
    public async Task GetTagGroupReportAsync_GivesTheSplit_50To30To20UntilChanged()
    {
        // Arrange
        await SeedAccountAsync();

        // Act
        TagGroupReport before =
            await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        await ChangeSplitAsync(70, 20, 10);
        TagGroupReport after = await BuildSubject().GetTagGroupReportAsync(new FilterTransactions(), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((before.Split.Needs, before.Split.Wants, before.Split.Savings)).IsEqualTo((50, 30, 20));
            await Assert.That((after.Split.Needs, after.Split.Wants, after.Split.Savings)).IsEqualTo((70, 20, 10));
            await Assert.That(before.Months.Count).IsEqualTo(0);
        }
    }

    private Task<TestingScenario> SeedAccountAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

    private Task<TestingScenario> SeedTagsAsync() =>
        SeedAccountAsync()
            .Do(s => s.ClassificationScenario.WithClassification("need", Username, "Rent", TagGroup.Need))
            .Do(s => s.ClassificationScenario.WithClassification("want", Username, "Eating out", TagGroup.Want))
            .Do(s => s.ClassificationScenario.WithClassification("savings", Username, "Rainy day", TagGroup.Savings));

    private static TransactionDetails Transaction(decimal amount, DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount, OccurredAt = occurredAt, Category = "PURCHASE", ProviderClassifications = []
        };

    private async Task SplitAsync(string transactionName, params (decimal Amount, string? Tag)[] parts)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid id = Scenario.TransactionMappings[transactionName];
        BankTransaction transaction = await context.BankTransactions.SingleAsync(x => x.Id == id, CancellationToken);

        List<Guid> tagIds = parts.Select(x => x.Tag).OfType<string>()
            .Select(x => Scenario.ClassificationMappings[x]).ToList();

        List<CustomClassification> tags = await context.CustomClassifications.Where(x => tagIds.Contains(x.Id))
            .ToListAsync(CancellationToken);

        transaction.Split(parts.Select(x => new TransactionSplit(x.Amount,
            x.Tag is null ? null : Scenario.ClassificationMappings[x.Tag], null)).ToList(), tags, transaction.UserId);

        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task ChangeSplitAsync(int needs, int wants, int savings)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        TagGroupSplit split = new(Scenario.UserMappings[Username]);
        split.Change(needs, wants, savings);
        context.TagGroupSplits.Add(split);
        await context.SaveChangesAsync(CancellationToken);
    }

    private ReportService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<ReportService>.Instance,
            new FixedTimeProvider(January15), new AccountScope(CurrentUserFor(Username)));
}
