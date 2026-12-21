using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NotificationKind = FinanceTracker.Domain.Notifications.NotificationKind;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Sharing;

/// <summary>
/// Sam's home, valued four months ago with a reminder every 3 months, seen by Alex.
/// </summary>
public class AssetSharingTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly INotifier _notifier = Substitute.For<INotifier>();
    private ServiceProvider _services = null!;
    private Guid _linkId;
    private Guid _homeId;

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

        Asset home = await Assets(Sam).AddAssetAsync(new NewAsset
        {
            Name = "Home",
            Kind = AssetKind.Property,
            Value = 250_000m,
            ValuedOn = Today.AddMonths(-4),
            RemindEveryMonths = 3
        }, CancellationToken);

        _homeId = home.Id;
    }

    [After(Test)]
    public async Task DisposeServicesAsync() => await _services.DisposeAsync();

    [Test]
    public async Task NotShared_IsntTheirs()
    {
        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(await Assets(Alex).GetAssetsAsync(CancellationToken).ToListAsync(CancellationToken))
                .IsEmpty();

            await Assert.That(() => Assets(Alex).GetAssetAsync(_homeId, CancellationToken))
                .Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task SharedReadOnly_TheySeeIt_ButCantChangeOrDeleteIt()
    {
        // Arrange
        await ShareAsync(ShareMode.ReadOnly);

        // Act
        Asset seen = (await Assets(Alex).GetAssetsAsync(CancellationToken).ToListAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((seen.Name, seen.SharedBy, seen.CanChange))
                .IsEqualTo(("Home", (string?)"Sam Taylor", false));

            await Assert.That(() => Assets(Alex).SetValueAsync(_homeId,
                    new SetAssetValue { On = Today, Value = 260_000m }, CancellationToken))
                .Throws<NotFoundException>();

            await Assert.That(() => Assets(Alex).UpdateAssetAsync(_homeId, Save("Our home"), CancellationToken))
                .Throws<NotFoundException>();

            await Assert.That(() => Assets(Alex).DeleteAssetAsync(_homeId, CancellationToken))
                .Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task SharedWithChanges_TheyValueIt_AndItsOwnerSeesWhoDid()
    {
        // Arrange
        await ShareAsync(ShareMode.AllowChanges);

        // Act
        await Assets(Alex).SetValueAsync(_homeId, new SetAssetValue { On = Today, Value = 260_000m },
            CancellationToken);

        // Assert
        List<SharingActivityLine> activity = await Sharing(Sam).GetActivityAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That((await Assets(Sam).GetAssetAsync(_homeId, CancellationToken)).Value)
                .IsEqualTo(260_000m);

            await Assert.That(activity.Select(static x => x.What)).IsEquivalentTo(["changed the Home asset"]);

            await Assert.That(() => Assets(Alex).DeleteAssetAsync(_homeId, CancellationToken))
                .Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task SharedWithChanges_RenamedToAnotherOfTheOwnersNames_IsRefused()
    {
        // Arrange
        await Assets(Sam).AddAssetAsync(new NewAsset
        {
            Name = "Pension", Kind = AssetKind.Pension, Value = 40_000m, ValuedOn = Today
        }, CancellationToken);

        await ShareAsync(ShareMode.AllowChanges);

        // Act and assert
        await Assert.That(() => Assets(Alex).UpdateAssetAsync(_homeId, Save("Pension"), CancellationToken))
            .Throws<NameTakenException>();
    }

    [Test]
    public async Task Delete_TakesItsSharesWithIt()
    {
        // Arrange
        await ShareAsync(ShareMode.ReadOnly);

        // Act
        await Assets(Sam).DeleteAssetAsync(_homeId, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        await Assert.That(await context.Shares.CountAsync(
            static x => x.ItemType == Domain.Sharing.ShareItemType.Asset, CancellationToken)).IsEqualTo(0);
    }

    [Test]
    public async Task Sharing_ListsTheirAssetsToShare()
    {
        // Act
        LinkShares? shares = await Sharing(Sam).GetSharesAsync(_linkId, CancellationToken);

        // Assert
        await Assert.That(shares!.YourItems.Where(static x => x.Kind == SharedItemKind.Asset)
            .Select(static x => x.Name)).IsEquivalentTo(["Home"]);
    }

    [Test]
    public async Task NetWorth_ASharedAsset_CountsInEveryone_NotJustMe()
    {
        // Arrange
        await ShareAsync(ShareMode.ReadOnly);

        // Act
        NetWorthHistory everyone = await NetWorth(Alex).GetNetWorthAsync(null, CancellationToken);
        await Sharing(Alex).ChangeViewAsync(new ChangeSharingView { IncludeShared = false }, CancellationToken);
        NetWorthHistory justMe = await NetWorth(Alex).GetNetWorthAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(everyone.Breakdown.Select(static x => x.Name)).Contains("Home · Sam Taylor's");
            await Assert.That(everyone.Points[^1].NetWorth).IsEqualTo(250_000m);
            await Assert.That(justMe.Points).IsEmpty();
        }
    }

    [Test]
    [Arguments(ShareMode.AllowChanges, true)]
    [Arguments(ShareMode.ReadOnly, false)]
    public async Task Notify_DueANewValue_RemindsThemOnlyWhenTheyCanChangeIt(ShareMode mode, bool reminded)
    {
        // Arrange
        await ShareAsync(mode);

        // Act
        await Notices(Alex).NotifyAsync(CancellationToken);

        // Assert
        int calls = _notifier.ReceivedCalls().Count();
        await Assert.That(calls).IsEqualTo(reminded ? 1 : 0);

        if (reminded)
        {
            await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.AssetValueDue, Arg.Any<string>(),
                "Sam Taylor's Home is due a new value", "Sam Taylor's Home is due a new value", Arg.Any<string>(),
                AssetNotices.AssetsLink, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    [Arguments(ShareMode.AllowChanges, true)]
    [Arguments(ShareMode.ReadOnly, false)]
    public async Task PayIntoAsset_FromTheirOwnAccount_AddsToItsValueOnlyWhenTheyCanChangeIt(ShareMode mode,
        bool allowed)
    {
        // Arrange
        await ShareAsync(mode);

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("alex-bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("alex-current", "alex-bank"))
            .Do(s => s.TransactionScenario.WithTransaction("overpayment", "alex-current",
                new TransactionDetails(Guid.NewGuid().ToString(), "HOME IMPROVEMENTS", TransactionType.Debit,
                    "PURCHASE", -5_000m, "GBP", DateTime.UtcNow, false, [], TransactionMetadata.None, false)));

        PayIntoAsset link = new() { AssetId = _homeId };

        // Act
        Func<Task> paying = () => Assets(Alex).PayIntoAssetAsync(Scenario.TransactionMappings["overpayment"], link,
            CancellationToken);

        // Assert
        if (allowed)
        {
            await paying();
            Asset home = await Assets(Sam).GetAssetAsync(_homeId, CancellationToken);

            using (Assert.Multiple())
            {
                await Assert.That(home.Value).IsEqualTo(255_000m);
                await Assert.That(home.Payments).IsEmpty();
            }
        }
        else
        {
            await Assert.That(paying).Throws<NotFoundException>();
        }
    }

    private Task<LinkShares> ShareAsync(ShareMode mode) =>
        Sharing(Sam).ChangeItemSharesAsync(_linkId, new ChangeItemShares
        {
            Items = [new ItemShareChoice { Kind = SharedItemKind.Asset, ItemId = _homeId, Mode = mode }]
        }, CancellationToken);

    private static SaveAsset Save(string name) => new()
    {
        Name = name,
        Kind = AssetKind.Property,
        RemindEveryMonths = 3
    };

    private AssetsService Assets(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<AssetsService>.Instance, TimeProvider.System,
            new AccountScope(CurrentUserFor(username)));

    private NetWorthService NetWorth(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<NetWorthService>.Instance, TimeProvider.System,
            new AccountScope(CurrentUserFor(username)));

    private AssetNotices Notices(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<AssetNotices>.Instance, TimeProvider.System,
            _notifier);

    private SharingService Sharing(string username) =>
        SharingTestServices.Build(CurrentUserFor(username), DbContextFactory,
            _services.GetRequiredService<IServiceScopeFactory>());
}
