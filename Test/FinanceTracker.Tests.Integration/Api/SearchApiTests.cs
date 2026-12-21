using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Integration.Http;

namespace FinanceTracker.Tests.Integration.Api;

public class SearchApiTests : IntegrationTestBase
{
    [Test]
    public async Task RecentSearches_RememberedAndCleared_ThroughTheApi()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ISearchService service = ApiFor(user).Get<ISearchService>();

        // Act
        await service.RememberSearchAsync(new RememberSearch { Search = "coffee" }, CancellationToken);

        List<string> remembered = await service.RememberSearchAsync(new RememberSearch { Search = "rent" },
            CancellationToken);

        List<string> listed = await service.GetRecentSearchesAsync(CancellationToken);
        await service.ClearRecentSearchesAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(remembered).IsEquivalentTo(["rent", "coffee"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(listed).IsEquivalentTo(remembered, TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(await service.GetRecentSearchesAsync(CancellationToken)).IsEmpty();
        }
    }

    [Test]
    public async Task Remember_Blank_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ISearchService service = ApiFor(user).Get<ISearchService>();

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.RememberSearchAsync(new RememberSearch { Search = " " }, CancellationToken));
    }

    [Test]
    public async Task Names_NewUser_HasNone()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        // Act
        List<SearchName> names = await ApiFor(user).Get<ISearchService>().GetNamesAsync(CancellationToken);

        // Assert
        await Assert.That(names).IsEmpty();
    }
}
