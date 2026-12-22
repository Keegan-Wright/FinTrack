using FinanceTracker.Client.Components.Search;
using FinanceTracker.Contracts.Search;

namespace FinanceTracker.Tests.Unit.Client.Search;

public class SearchMatcherTests
{
    private static readonly Guid DebtId = Guid.NewGuid();
    private static readonly Guid AccountId = Guid.NewGuid();

    private static readonly List<SearchName> Names =
    [
        new() { Kind = SearchNameKind.Account, Id = AccountId, Name = "Joint" },
        new() { Kind = SearchNameKind.Tag, Id = Guid.NewGuid(), Name = "Café trips" },
        new() { Kind = SearchNameKind.Budget, Id = Guid.NewGuid(), Name = "Eating out" },
        new() { Kind = SearchNameKind.Budget, Id = Guid.NewGuid(), Name = "Outings" },
        new() { Kind = SearchNameKind.Debt, Id = DebtId, Name = "Car loan" }
    ];

    [Test]
    public async Task Pages_ByTitle_StartingWithItFirst()
    {
        // Act
        List<SearchResult> found = SearchMatcher.Pages("bud", isAdmin: false);

        // Assert
        await Assert.That(found.Select(static x => x.Title).First()).IsEqualTo("Budgets");
    }

    [Test]
    public async Task Pages_ByKeyword()
    {
        // Act
        List<SearchResult> found = SearchMatcher.Pages("export", isAdmin: false);

        // Assert
        await Assert.That(found.Select(static x => (x.Title, x.Href))).IsEquivalentTo([("Your data", "YourData")]);
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, true)]
    public async Task Pages_AdminPages_OnlyForAdmins(bool isAdmin, bool found) =>
        await Assert.That(SearchMatcher.Pages("automation", isAdmin).Any(static x => x.Href == "Automation"))
            .IsEqualTo(found);

    [Test]
    [Arguments("")]
    [Arguments("  ")]
    public async Task Pages_NothingTyped_FindsNothing(string query) =>
        await Assert.That(SearchMatcher.Pages(query, isAdmin: true)).IsEmpty();

    [Test]
    public async Task Names_StartingWithItFirst_ThenAWordStartingWithIt()
    {
        // Act
        List<SearchResult> found = SearchMatcher.Names(Names, "out");

        // Assert
        await Assert.That(found.Select(static x => x.Title)).IsEquivalentTo(["Outings", "Eating out"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Names_IgnoreCaseAndAccents()
    {
        // Act
        List<SearchResult> found = SearchMatcher.Names(Names, "CAFE");

        // Assert
        await Assert.That(found.Select(static x => (x.Title, x.Kind))).IsEquivalentTo([("Café trips", "Tag")]);
    }

    [Test]
    public async Task Names_OpenWhereTheyAre()
    {
        // Act
        SearchResult account = SearchMatcher.Names(Names, "joint").Single();
        SearchResult debt = SearchMatcher.Names(Names, "car").Single();
        SearchResult tag = SearchMatcher.Names(Names, "café").Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(account.Href).IsEqualTo($"Transactions#account={AccountId}");
            await Assert.That(debt.Href).IsEqualTo($"Debts/{DebtId}");
            await Assert.That(tag.Href).IsEqualTo("Transactions#tag=Caf%C3%A9%20trips");
        }
    }

    [Test]
    public async Task RulesViewsAssetsAndDocuments_OpenWhereTheyAre()
    {
        // Arrange
        Guid ruleId = Guid.NewGuid();
        Guid viewId = Guid.NewGuid();
        Guid assetId = Guid.NewGuid();

        List<SearchName> names =
        [
            new() { Kind = SearchNameKind.Rule, Id = ruleId, Name = "Coffee is eating out" },
            new() { Kind = SearchNameKind.SavedView, Id = viewId, Name = "Joint bills", Link = "#tag=Bills" },
            new() { Kind = SearchNameKind.Asset, Id = assetId, Name = "Pension" },
            new() { Kind = SearchNameKind.Document, Id = Guid.NewGuid(), Name = "receipt.pdf", Detail = "Corner shop" }
        ];

        // Act
        SearchResult rule = SearchMatcher.Names(names, "coffee").Single();
        SearchResult view = SearchMatcher.Names(names, "joint").Single();
        SearchResult asset = SearchMatcher.Names(names, "pension").Single();
        SearchResult document = SearchMatcher.Names(names, "receipt").Single();
        List<SearchResult> byTransaction = SearchMatcher.Names(names, "corner");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(rule.Href).IsEqualTo($"Rules/{ruleId}");
            await Assert.That(view.Href).IsEqualTo($"Transactions?view={viewId}#tag=Bills");
            await Assert.That(asset.Href).IsEqualTo($"Assets/{assetId}");
            await Assert.That((document.Kind, document.Href)).IsEqualTo(("Document · Corner shop", "Documents"));
            // Documents are found by file name only
            await Assert.That(byTransaction).IsEmpty();
        }
    }

    [Test]
    public async Task AllTransactions_SearchesTheTransactionsPage() =>
        await Assert.That(SearchMatcher.AllTransactions(" coffee shop ")).IsEqualTo("Transactions#text=coffee%20shop");
}
