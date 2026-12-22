using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// The Places report and renaming places through the API, over last month.
/// </summary>
public class PlaceApiTests : IntegrationTestBase
{
    [Test]
    public async Task Places_GroupsEachVisit()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService reports = ApiFor(user).Get<IReportService>();

        // Act
        PlacesReport report = await reports.GetPlacesAsync(new FilterTransactions(), CancellationToken);

        // Assert
        PlaceSummary shop = report.Places.Single(static x => x.Name == "Corner Shop");

        using (Assert.Multiple())
        {
            await Assert.That(shop.Visits).IsEqualTo(2);
            await Assert.That(shop.Spent).IsEqualTo(9m);
        }
    }

    [Test]
    public async Task Rename_ToAnotherPlacesName_MergesThem_AndIsInTheKnownPlaces()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        ApiSession api = ApiFor(user);
        IPlacesService places = api.Get<IPlacesService>();

        // Act
        await places.RenamePlaceAsync(new RenamePlace { Place = "Bean Cafe", Name = "Corner Shop" },
            CancellationToken);

        // Assert
        PlacesReport report = await api.Get<IReportService>().GetPlacesAsync(new FilterTransactions(),
            CancellationToken);

        KnownPlaces known = await places.GetKnownPlacesAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(report.Places.Single().Visits).IsEqualTo(3);
            await Assert.That(known.Names).IsEquivalentTo(["Corner Shop"]);
        }
    }

    [Test]
    public async Task Rename_WithoutAName_IsRefused()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IPlacesService places = ApiFor(user).Get<IPlacesService>();

        // Act and assert
        await Assert.ThrowsAsync<HttpRequestException>(() => places.RenamePlaceAsync(
            new RenamePlace { Place = "Bean Cafe", Name = " " }, CancellationToken));
    }

    [Test]
    public async Task Places_SomeoneElses_AreNotSeen()
    {
        // Arrange
        await SeedAsync();
        SignedInUser other = await RegisterUserAsync();
        IReportService reports = ApiFor(other).Get<IReportService>();

        // Act
        PlacesReport report = await reports.GetPlacesAsync(new FilterTransactions(), CancellationToken);

        // Assert
        await Assert.That(report.Places).IsEmpty();
    }

    /// <summary>
    /// Two visits to the corner shop and one to a cafe, last month.
    /// </summary>
    private async Task<SignedInUser> SeedAsync()
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "current-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.TransactionScenario.WithTransaction("shop-1", "current",
                Details("CARD PAYMENT TO CORNER SHOP 1234", -5m)))
            .Do(s => s.TransactionScenario.WithTransaction("shop-2", "current",
                Details("CONTACTLESS CORNER SHOP GB", -4m)))
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "current", Details("SQ *BEAN CAFE", -3m)));

        return user;
    }

    private static TransactionDetails Details(string description, decimal amount)
    {
        DateTime now = DateTime.UtcNow;
        DateTime lastMonth = new DateTime(now.Year, now.Month, 10, 12, 0, 0, DateTimeKind.Utc).AddMonths(-1);

        return new TransactionDetails($"tx-{Guid.NewGuid():N}", description, TransactionType.Debit, "PURCHASE", amount,
            "GBP", lastMonth, false, [], TransactionMetadata.None, false);
    }
}
