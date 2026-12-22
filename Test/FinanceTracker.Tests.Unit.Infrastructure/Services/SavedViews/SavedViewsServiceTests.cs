using FinanceTracker.Contracts;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.SavedViews;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Infrastructure.Services.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NotificationKind = FinanceTracker.Domain.Notifications.NotificationKind;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.SavedViews;

/// <summary>
/// Sam's saved views, and those Sam shares with Alex.
/// </summary>
public class SavedViewsServiceTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";
    private const string Bills = "#period=last-3-months&tag=Bills";

    private ServiceProvider _services = null!;
    private Guid _linkId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        List<(Guid UserId, NotificationKind Kind, string Title)> raised = [];
        ServiceCollection services = new();
        services.AddCurrentUser();
        services.AddScoped<INotifier>(sp => new RecordingNotifier(sp.GetRequiredService<ICurrentUser>(), raised));
        services.AddTransferMatching(DbContextFactory);
        _services = services.BuildServiceProvider();

        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam));

        InviteOutcome sent = await Sharing(Sam).InviteAsync(new InviteToShare { Who = Alex }, CancellationToken);
        await Sharing(Alex).AcceptAsync(sent.Link!.Id, CancellationToken);
        _linkId = sent.Link.Id;
    }

    [After(Test)]
    public async Task DisposeServicesAsync() => await _services.DisposeAsync();

    [Test]
    public async Task Add_IsListedByName_WithItsFilters()
    {
        // Arrange
        await AddAsync(Sam, "Joint bills", Bills);

        // Act
        await AddAsync(Sam, "  Eating out ", "#tag=Food");

        // Assert
        List<SavedView> views = await Views(Sam).GetSavedViewsAsync(CancellationToken);

        await Assert.That(views.Select(static x => (x.Name, x.Link, x.SharedBy, x.CanChange, x.IsPinned)))
            .IsEquivalentTo([
                ("Eating out", "#tag=Food", (string?)null, true, false),
                ("Joint bills", Bills, (string?)null, true, false)
            ], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Add_NameTheyAlreadyUse_IsRefused()
    {
        // Arrange
        await AddAsync(Sam, "Joint bills", Bills);

        // Act and assert
        await Assert.ThrowsAsync<NameTakenException>(() => AddAsync(Sam, "joint BILLS ", "#tag=Food"));
    }

    [Test]
    public async Task Add_NameSomeoneElseUses_IsTheirOwn()
    {
        // Arrange
        await AddAsync(Sam, "Joint bills", Bills);

        // Act
        SavedView alexs = await AddAsync(Alex, "Joint bills", "#tag=Food");

        // Assert
        await Assert.That(alexs.Name).IsEqualTo("Joint bills");
    }

    [Test]
    public async Task Update_RenamesIt_AndSavesTheNewFilters()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);

        // Act
        SavedView updated = await Views(Sam).UpdateSavedViewAsync(view.Id,
            new SaveSavedView { Name = "Bills", Link = "#period=this-year&tag=Bills" }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updated.Name).IsEqualTo("Bills");
            await Assert.That(updated.Link).IsEqualTo("#period=this-year&tag=Bills");
        }
    }

    [Test]
    public async Task Pin_ThenUnpin_ShowsOnTheirDashboardOnlyWhilePinned()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);

        // Act
        SavedView pinned = await Views(Sam).PinSavedViewAsync(view.Id, pinned: true, CancellationToken);
        bool listedPinned = (await Views(Sam).GetSavedViewsAsync(CancellationToken)).Single().IsPinned;
        SavedView unpinned = await Views(Sam).PinSavedViewAsync(view.Id, pinned: false, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pinned.IsPinned).IsTrue();
            await Assert.That(listedPinned).IsTrue();
            await Assert.That(unpinned.IsPinned).IsFalse();
            await Assert.That((await Views(Sam).GetSavedViewsAsync(CancellationToken)).Single().IsPinned).IsFalse();
        }
    }

    [Test]
    public async Task Pin_Twice_IsOnePin()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);

        // Act
        await Views(Sam).PinSavedViewAsync(view.Id, pinned: true, CancellationToken);
        await Views(Sam).PinSavedViewAsync(view.Id, pinned: true, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.SavedViewPins.CountAsync(CancellationToken)).IsEqualTo(1);
    }

    [Test]
    public async Task Delete_TakesItsPinsAndSharesWithIt()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);
        await ShareAsync(view.Id, ShareMode.ReadOnly);
        await Views(Sam).PinSavedViewAsync(view.Id, pinned: true, CancellationToken);
        await Views(Alex).PinSavedViewAsync(view.Id, pinned: true, CancellationToken);

        // Act
        bool deleted = await Views(Sam).DeleteSavedViewAsync(view.Id, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(deleted).IsTrue();
            await Assert.That(await Views(Alex).GetSavedViewsAsync(CancellationToken)).IsEmpty();
            await Assert.That(await context.SavedViewPins.CountAsync(CancellationToken)).IsEqualTo(0);

            await Assert.That(await context.Shares.CountAsync(
                x => x.ItemType == Domain.Sharing.ShareItemType.SavedView, CancellationToken)).IsEqualTo(0);
        }
    }

    [Test]
    public async Task SharedReadOnly_TheyOpenAndPinIt_ButCantChangeOrDeleteIt()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);

        // Act
        await ShareAsync(view.Id, ShareMode.ReadOnly);

        // Assert
        SavedView seen = (await Views(Alex).GetSavedViewsAsync(CancellationToken)).Single();

        using (Assert.Multiple())
        {
            await Assert.That((seen.Name, seen.Link, seen.SharedBy, seen.CanChange))
                .IsEqualTo(("Joint bills", Bills, (string?)"Sam Taylor", false));

            await Assert.That((await Views(Alex).PinSavedViewAsync(view.Id, pinned: true, CancellationToken))
                .IsPinned).IsTrue();

            await Assert.ThrowsAsync<NotFoundException>(() => Views(Alex).UpdateSavedViewAsync(view.Id,
                new SaveSavedView { Name = "Mine now", Link = Bills }, CancellationToken));

            await Assert.That(await Views(Alex).DeleteSavedViewAsync(view.Id, CancellationToken)).IsFalse();

            await Assert.That((await Views(Sam).GetSavedViewsAsync(CancellationToken)).Single().IsPinned)
                .IsFalse();
        }
    }

    [Test]
    public async Task SharedWithChanges_TheyRenameIt_AndItsOwnerSeesWhoDid()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);
        await ShareAsync(view.Id, ShareMode.AllowChanges);

        // Act
        await Views(Alex).UpdateSavedViewAsync(view.Id, new SaveSavedView { Name = "House bills", Link = Bills },
            CancellationToken);

        // Assert
        List<SharingActivityLine> activity = await Sharing(Sam).GetActivityAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That((await Views(Sam).GetSavedViewsAsync(CancellationToken)).Single().Name)
                .IsEqualTo("House bills");

            await Assert.That(activity.Select(static x =>
                x.What)).IsEquivalentTo(["changed the House bills saved view"]);
        }
    }

    [Test]
    public async Task SharedWithChanges_RenamedToAnotherOfTheOwnersNames_IsRefused()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);
        await AddAsync(Sam, "Eating out", "#tag=Food");
        await ShareAsync(view.Id, ShareMode.AllowChanges);

        // Act and assert
        await Assert.ThrowsAsync<NameTakenException>(() => Views(Alex).UpdateSavedViewAsync(view.Id,
            new SaveSavedView { Name = "Eating out", Link = Bills }, CancellationToken));
    }

    [Test]
    public async Task NotShared_IsntTheirs()
    {
        // Arrange
        SavedView view = await AddAsync(Sam, "Joint bills", Bills);

        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(await Views(Alex).GetSavedViewsAsync(CancellationToken)).IsEmpty();

            await Assert.ThrowsAsync<NotFoundException>(() =>
                Views(Alex).PinSavedViewAsync(view.Id, pinned: true, CancellationToken));
        }
    }

    [Test]
    public async Task Sharing_ListsTheirViewsToShare()
    {
        // Arrange
        await AddAsync(Sam, "Joint bills", Bills);

        // Act
        LinkShares? shares = await Sharing(Sam).GetSharesAsync(_linkId, CancellationToken);

        // Assert
        await Assert.That(shares!.YourItems.Where(static x => x.Kind == SharedItemKind.SavedView).Select(static x =>
            x.Name))
            .IsEquivalentTo(["Joint bills"]);
    }

    private Task<SavedView> AddAsync(string username, string name, string link) =>
        Views(username).AddSavedViewAsync(new SaveSavedView { Name = name, Link = link }, CancellationToken);

    private Task<LinkShares> ShareAsync(Guid id, ShareMode mode) =>
        Sharing(Sam).ChangeItemSharesAsync(_linkId, new ChangeItemShares
        {
            Items = [new ItemShareChoice { Kind = SharedItemKind.SavedView, ItemId = id, Mode = mode }]
        }, CancellationToken);

    private SavedViewsService Views(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<SavedViewsService>.Instance);

    private SharingService Sharing(string username) =>
        SharingTestServices.Build(CurrentUserFor(username), DbContextFactory,
            _services.GetRequiredService<IServiceScopeFactory>());
}
