using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Search;
using FinanceTracker.Tests.Unit.Infrastructure.Services.Exports;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using HouseholdMember = FinanceTracker.Contracts.HouseholdMember.HouseholdMember;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Search;

/// <summary>
/// The names search finds, from each kind's own service, and each user's recent searches.
/// </summary>
public class SearchServiceTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";

    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly IClassificationService _classificationService = Substitute.For<IClassificationService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IBillsService _billsService = Substitute.For<IBillsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly IHouseholdMemberService _householdMemberService = Substitute.For<IHouseholdMemberService>();
    private readonly IRulesService _rulesService = Substitute.For<IRulesService>();
    private readonly ISavedViewsService _savedViewsService = Substitute.For<ISavedViewsService>();
    private readonly IAssetsService _assetsService = Substitute.For<IAssetsService>();
    private readonly IDocumentsService _documentsService = Substitute.For<IDocumentsService>();

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam));

        _budgetsService.GetAccountsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new BudgetAccount { AccountId = Guid.NewGuid(), Name = "Joint" }));

        _classificationService.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new Contracts.Classifications.Classification { ClassificationId = Guid.NewGuid(), Tag = "Holiday" },
            new Contracts.Classifications.Classification { ClassificationId = Guid.NewGuid(), Tag = " " }));

        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new Budget { Id = Guid.NewGuid(), Name = "Groceries" }));

        _budgetsService.GetOneOffBudgetsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new Budget { Id = Guid.NewGuid(), Name = "Spain" }));

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new SavingsGoal { Id = Guid.NewGuid(), Name = "New car" }));

        _billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new Bill { Id = Guid.NewGuid(), Name = "Council tax", Payee = "Council", AccountName = "Joint" }));

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new Debt { Id = Guid.NewGuid(), Name = "Car loan", Forecast = new DebtForecast() }));

        _householdMemberService.GetHouseholdMembersAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new HouseholdMember { Id = Guid.NewGuid(), FirstName = "Jo", LastName = "Taylor" }));

        _rulesService.GetRulesAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new Rule { Id = Guid.NewGuid(), Name = "Coffee is eating out" }));

        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>()).Returns(
            [new SavedView { Id = Guid.NewGuid(), Name = "Joint bills", Link = "#tag=Bills" }]);

        _assetsService.GetAssetsAsync(Arg.Any<CancellationToken>()).Returns(Each(
            new Asset { Id = Guid.NewGuid(), Name = "Pension" }));

        _documentsService.GetDocumentedTransactionsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new DocumentedTransaction
            {
                Transaction = TransactionCsvTests.Transaction("Corner shop", -10m),
                Documents = [Document("receipt.pdf"), Document("warranty.pdf")]
            },
            new DocumentedTransaction { Transaction = TransactionCsvTests.Transaction("Online shop", -25m) }
        ]);
    }

    [Test]
    public async Task GetNames_HasEveryKind_LeavingOutBlankTags()
    {
        // Act
        List<SearchName> names = await Search(Sam).GetNamesAsync(CancellationToken);

        // Assert
        await Assert.That(names.Select(static x => (x.Kind, x.Name))).IsEquivalentTo([
            (SearchNameKind.Account, "Joint"),
            (SearchNameKind.Tag, "Holiday"),
            (SearchNameKind.Budget, "Groceries"),
            (SearchNameKind.Budget, "Spain"),
            (SearchNameKind.SavingsGoal, "New car"),
            (SearchNameKind.Bill, "Council tax"),
            (SearchNameKind.Debt, "Car loan"),
            (SearchNameKind.HouseholdMember, "Jo Taylor"),
            (SearchNameKind.Rule, "Coffee is eating out"),
            (SearchNameKind.SavedView, "Joint bills"),
            (SearchNameKind.Asset, "Pension"),
            (SearchNameKind.Document, "receipt.pdf"),
            (SearchNameKind.Document, "warranty.pdf")
        ]);
    }

    [Test]
    public async Task GetNames_SavedViewCarriesItsFilters_DocumentItsTransaction()
    {
        // Act
        List<SearchName> names = await Search(Sam).GetNamesAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(names.Single(static x => x.Kind == SearchNameKind.SavedView).Link)
                .IsEqualTo("#tag=Bills");

            await Assert.That(names.Where(static x => x.Kind == SearchNameKind.Document).Select(static x => x.Detail
                ?? string.Empty))
                .IsEquivalentTo(["Corner shop", "Corner shop"]);
        }
    }

    [Test]
    public async Task GetRecent_NoneYet_IsEmpty() =>
        await Assert.That(await Search(Sam).GetRecentSearchesAsync(CancellationToken)).IsEmpty();

    [Test]
    public async Task Remember_IsListedNewestFirst()
    {
        // Arrange
        await RememberAsync(Sam, "coffee");

        // Act
        List<string> returned = await RememberAsync(Sam, "rent");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(returned).IsEquivalentTo(["rent", "coffee"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(await Search(Sam).GetRecentSearchesAsync(CancellationToken))
                .IsEquivalentTo(["rent", "coffee"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Remember_IsOnlyTheirs()
    {
        // Act
        await RememberAsync(Sam, "coffee");

        // Assert
        await Assert.That(await Search(Alex).GetRecentSearchesAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task Remember_IsEncryptedAtRest()
    {
        // Act
        await RememberAsync(Sam, "pharmacy");

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        string stored = await context.Database
            .SqlQueryRaw<string>("SELECT \"Searches\" AS \"Value\" FROM \"RecentSearches\"")
            .SingleAsync(CancellationToken);

        await Assert.That(stored).DoesNotContain("pharmacy");
    }

    [Test]
    public async Task Clear_ForgetsOnlyTheirs()
    {
        // Arrange
        await RememberAsync(Sam, "coffee");
        await RememberAsync(Alex, "rent");

        // Act
        await Search(Sam).ClearRecentSearchesAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(await Search(Sam).GetRecentSearchesAsync(CancellationToken)).IsEmpty();

            await Assert.That(await Search(Alex).GetRecentSearchesAsync(CancellationToken))
                .IsEquivalentTo(["rent"]);
        }
    }

    private Task<List<string>> RememberAsync(string username, string search) =>
        Search(username).RememberSearchAsync(new RememberSearch { Search = search }, CancellationToken);

    private SearchService Search(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<SearchService>.Instance, _budgetsService,
            _classificationService, _savingsGoalsService, _billsService, _debtsService, _householdMemberService,
            _rulesService, _savedViewsService, _assetsService, _documentsService);


    private static Document Document(string fileName) => new()
    {
        Id = Guid.NewGuid(),
        FileName = fileName,
        ContentType = "application/pdf"
    };

    private static async IAsyncEnumerable<T> Each<T>(params T[] items)
    {
        foreach (T item in items)
        {
            yield return item;
        }

        await Task.CompletedTask;
    }
}
