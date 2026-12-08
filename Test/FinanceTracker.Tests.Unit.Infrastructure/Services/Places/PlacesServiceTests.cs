using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Places;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Places;
using FinanceTracker.Infrastructure.Reports;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Places;

/// <summary>
/// Renaming and merging places, with today in July 2025, so the Places report runs to June.
/// </summary>
public class PlacesServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Today = new(2025, 7, 15, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task RenamePlaceAsync_TheReportUsesTheNewName()
    {
        // Arrange
        await SeedAsync(Username, "mine")
            .Do(s => s.TransactionScenario.WithTransaction("shop", "mine", Spend("CORNER SHOP 1234", -5m)));

        // Act
        await BuildSubject(Username).RenamePlaceAsync(
            new RenamePlace { Place = "Corner Shop", Name = "Local shop" }, CancellationToken);

        // Assert
        PlaceSummary place = (await PlacesAsync(Username)).Places.Single();
        using (Assert.Multiple())
        {
            await Assert.That(place.Name).IsEqualTo("Local shop");
            await Assert.That(place.BankNames).IsEquivalentTo(["Corner Shop"]);
            await Assert.That(place.IsRenamed).IsTrue();
        }
    }

    [Test]
    public async Task RenamePlaceAsync_ToAnotherPlacesName_MergesThem()
    {
        // Arrange
        await SeedAsync(Username, "mine")
            .Do(s => s.TransactionScenario.WithTransaction("shop", "mine", Spend("CORNER SHOP 1234", -5m)))
            .Do(s => s.TransactionScenario.WithTransaction("express", "mine", Spend("CORNER SHOP EXPRESS", -3m)));

        // Act
        await BuildSubject(Username).RenamePlaceAsync(
            new RenamePlace { Place = "Corner Shop Express", Name = "corner shop" }, CancellationToken);

        // Assert, as the bank writes it more often
        PlaceSummary place = (await PlacesAsync(Username)).Places.Single();
        using (Assert.Multiple())
        {
            await Assert.That(place.Visits).IsEqualTo(2);
            await Assert.That(place.Spent).IsEqualTo(8m);
            await Assert.That(place.BankNames).IsEquivalentTo(["Corner Shop", "Corner Shop Express"]);
        }
    }

    [Test]
    public async Task RenamePlaceAsync_AMergedPlace_RenamesEveryPart()
    {
        // Arrange
        await SeedAsync(Username, "mine")
            .Do(s => s.TransactionScenario.WithTransaction("shop", "mine", Spend("CORNER SHOP 1234", -5m)))
            .Do(s => s.TransactionScenario.WithTransaction("express", "mine", Spend("CORNER SHOP EXPRESS", -3m)));
        PlacesService subject = BuildSubject(Username);
        await subject.RenamePlaceAsync(new RenamePlace { Place = "Corner Shop Express", Name = "Corner Shop" },
            CancellationToken);

        // Act
        await subject.RenamePlaceAsync(new RenamePlace { Place = "Corner Shop", Name = "Village shop" },
            CancellationToken);

        // Assert
        PlaceSummary place = (await PlacesAsync(Username)).Places.Single();
        using (Assert.Multiple())
        {
            await Assert.That(place.Name).IsEqualTo("Village shop");
            await Assert.That(place.Visits).IsEqualTo(2);
        }
    }

    [Test]
    public async Task ResetPlaceAsync_TakesAPlaceOutOfAMerge()
    {
        // Arrange
        await SeedAsync(Username, "mine")
            .Do(s => s.TransactionScenario.WithTransaction("shop", "mine", Spend("CORNER SHOP 1234", -5m)))
            .Do(s => s.TransactionScenario.WithTransaction("express", "mine", Spend("CORNER SHOP EXPRESS", -3m)));
        PlacesService subject = BuildSubject(Username);
        await subject.RenamePlaceAsync(new RenamePlace { Place = "Corner Shop Express", Name = "Corner Shop" },
            CancellationToken);

        // Act
        await subject.ResetPlaceAsync(new ResetPlace { BankName = "Corner Shop Express" }, CancellationToken);

        // Assert
        PlacesReport report = await PlacesAsync(Username);
        await Assert.That(report.Places.Select(static x => x.Name))
            .IsEquivalentTo(["Corner Shop", "Corner Shop Express"]);
    }

    [Test]
    public async Task ResetPlaceAsync_NotRenamed_ChangesNothing()
    {
        // Arrange
        await SeedAsync(Username, "mine");

        // Act
        await BuildSubject(Username).ResetPlaceAsync(new ResetPlace { BankName = "Corner Shop" }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.PlaceRenames.CountAsync(CancellationToken)).IsEqualTo(0);
    }

    [Test]
    public async Task RenamePlaceAsync_RulesOnThePlace_FollowTheNewName()
    {
        // Arrange, a rule on a name the bank doesn't use
        await SeedAsync(Username, "mine")
            .Do(s => s.TransactionScenario.WithTransaction("shop", "mine", Spend("GROCER STORE 1234", -5m)))
            .Do(s => s.RuleScenario.WithRule("weekly", Username, TagsWeeklyShop));
        PlacesService subject = BuildSubject(Username);
        Guid shopId = Scenario.TransactionMappings["shop"];
        Guid tagId = Scenario.ClassificationMappings["mine"];

        // Act
        await subject.RenamePlaceAsync(new RenamePlace { Place = "Grocer Store", Name = "Weekly shop" },
            CancellationToken);
        BankTransaction renamed = await LoadTransactionAsync(shopId);
        await subject.ResetPlaceAsync(new ResetPlace { BankName = "Grocer Store" }, CancellationToken);
        BankTransaction reset = await LoadTransactionAsync(shopId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renamed.CustomClassificationIds).IsEquivalentTo([tagId]);
            await Assert.That(reset.CustomClassificationIds).IsEmpty();
        }
    }

    [Test]
    public async Task RenamePlaceAsync_AnotherUsersPlaces_AreTheirOwn()
    {
        // Arrange
        await SeedAsync(Username, "mine")
            .Do(s => s.TransactionScenario.WithTransaction("shop", "mine", Spend("CORNER SHOP 1234", -5m)));
        await SeedAsync(OtherUsername, "theirs")
            .Do(s => s.TransactionScenario.WithTransaction("their-shop", "theirs", Spend("CORNER SHOP", -5m)));

        // Act
        await BuildSubject(OtherUsername).RenamePlaceAsync(
            new RenamePlace { Place = "Corner Shop", Name = "Their shop" }, CancellationToken);

        // Assert
        PlaceSummary mine = (await PlacesAsync(Username)).Places.Single();
        await Assert.That(mine.Name).IsEqualTo("Corner Shop");
    }

    [Test]
    public async Task GetKnownPlacesAsync_NamesEachPlaceOnce_AsTheUserDoes()
    {
        // Arrange
        await SeedAsync(Username, "mine")
            .Do(s => s.TransactionScenario.WithTransaction("shop-1", "mine", Spend("CORNER SHOP 1234", -5m)))
            .Do(s => s.TransactionScenario.WithTransaction("shop-2", "mine", Spend("CORNER SHOP 5678", -5m)))
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "mine", Spend("SQ *BEAN CAFE", -3m)));
        PlacesService subject = BuildSubject(Username);
        await subject.RenamePlaceAsync(new RenamePlace { Place = "Bean Cafe", Name = "Coffee" }, CancellationToken);

        // Act
        KnownPlaces places = await subject.GetKnownPlacesAsync(CancellationToken);

        // Assert
        await Assert.That(places.Names).IsEquivalentTo(["Coffee", "Corner Shop"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetRenamedPlacesAsync_GivesTheUsersOwn()
    {
        // Arrange
        await SeedAsync(Username, "mine");
        await SeedAsync(OtherUsername, "theirs");
        await BuildSubject(Username).RenamePlaceAsync(new RenamePlace { Place = "Corner Shop", Name = "Local" },
            CancellationToken);
        await BuildSubject(OtherUsername).RenamePlaceAsync(new RenamePlace { Place = "Bean Cafe", Name = "Coffee" },
            CancellationToken);

        // Act
        List<RenamedPlace> renamed = await BuildSubject(Username).GetRenamedPlacesAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        RenamedPlace only = renamed.Single();
        using (Assert.Multiple())
        {
            await Assert.That(only.Place).IsEqualTo("CORNERSHOP");
            await Assert.That(only.Name).IsEqualTo("Local");
        }
    }

    private Task<TestingScenario> SeedAsync(string username, string prefix) =>
        Scenario.Do(s => s.UserScenario.WithUser(username))
            .Do(s => s.BankConnectionScenario.WithConnection(prefix, username))
            .Do(s => s.BankAccountScenario.WithAccount(prefix, prefix))
            .Do(s => s.ClassificationScenario.WithClassification(prefix, username, "Shopping"));

    /// <summary>
    /// Adds the user's tag to anything at the place they call "Weekly shop".
    /// </summary>
    private Rule TagsWeeklyShop(Guid userId) =>
        new(userId, "Weekly shop", 0, RuleMatchMode.All,
            [new RuleCondition(RuleField.Place, RuleOperator.Equals, "Weekly shop")],
            [new RuleAction(RuleActionType.AddTag, Scenario.ClassificationMappings["mine"])]);

    private static TransactionDetails Spend(string description, decimal amount) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Amount = amount,
            Type = TransactionType.Debit,
            OccurredAt = new DateTime(2025, 6, 10, 12, 0, 0, DateTimeKind.Utc),
            IsPending = false,
            LabelledAsTransfer = false
        };

    private async Task<BankTransaction> LoadTransactionAsync(Guid id)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        return await context.BankTransactions.SingleAsync(x => x.Id == id, CancellationToken);
    }

    private Task<PlacesReport> PlacesAsync(string username) =>
        new ReportService(CurrentUserFor(username), DbContextFactory, NullLogger<ReportService>.Instance,
                new FixedTimeProvider(Today), new AccountScope(CurrentUserFor(username)))
            .GetPlacesAsync(new FilterTransactions(), CancellationToken);

    private PlacesService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<PlacesService>.Instance,
            new AccountScope(CurrentUserFor(username)),
            new RuleApplicationService(CurrentUserFor(username), DbContextFactory,
                NullLogger<RuleApplicationService>.Instance,
                new TransferMatchingService(CurrentUserFor(username), DbContextFactory,
                    NullLogger<TransferMatchingService>.Instance, TimeProvider.System, TestMetrics.Unobserved),
                new AccountScope(CurrentUserFor(username)), TimeProvider.System, TestMetrics.Unobserved));
}
