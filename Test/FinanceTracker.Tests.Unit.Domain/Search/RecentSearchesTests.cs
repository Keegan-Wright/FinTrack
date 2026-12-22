using FinanceTracker.Domain.Search;

namespace FinanceTracker.Tests.Unit.Domain.Search;

[Category("Domain")]
public class RecentSearchesTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Test]
    public async Task Remember_PutsTheNewestFirst()
    {
        // Arrange
        RecentSearches recent = new(UserId);

        // Act
        recent.Remember("coffee");
        recent.Remember("rent");

        // Assert
        await Assert.That(recent.Searches).IsEquivalentTo(["rent", "coffee"]);
    }

    [Test]
    public async Task Remember_AlreadyThere_MovesUpRatherThanShowingTwice()
    {
        // Arrange
        RecentSearches recent = new(UserId);
        recent.Remember("coffee");
        recent.Remember("rent");

        // Act
        recent.Remember("Coffee");

        // Assert
        await Assert.That(recent.Searches).IsEquivalentTo(["Coffee", "rent"]);
    }

    [Test]
    public async Task Remember_MoreThanAreKept_DropsTheOldest()
    {
        // Arrange
        RecentSearches recent = new(UserId);

        for (int search = 1; search <= RecentSearches.MostKept; search++)
        {
            recent.Remember($"search {search}");
        }

        // Act
        recent.Remember("newest");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(recent.Searches.Count).IsEqualTo(RecentSearches.MostKept);
            await Assert.That(recent.Searches[0]).IsEqualTo("newest");
            await Assert.That(recent.Searches).DoesNotContain("search 1");
        }
    }

    [Test]
    public async Task Remember_TrimsIt()
    {
        // Arrange
        RecentSearches recent = new(UserId);

        // Act
        recent.Remember("  coffee ");

        // Assert
        await Assert.That(recent.Searches).IsEquivalentTo(["coffee"]);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Remember_Blank_IsRefused(string search) =>
        await Assert.That(() => new RecentSearches(UserId).Remember(search)).Throws<ArgumentException>();

    [Test]
    public async Task Remember_TooLong_IsRefused() =>
        await Assert.That(() => new RecentSearches(UserId).Remember(new string('a', RecentSearches.MaxLength + 1)))
            .Throws<ArgumentException>();

    [Test]
    public async Task Clear_ForgetsThemAll()
    {
        // Arrange
        RecentSearches recent = new(UserId);
        recent.Remember("coffee");

        // Act
        recent.Clear();

        // Assert
        await Assert.That(recent.Searches).IsEmpty();
    }
}
