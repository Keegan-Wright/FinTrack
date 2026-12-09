using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Http;
using Microsoft.EntityFrameworkCore;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;

namespace FinanceTracker.Tests.Integration.Api;

public class AssetApiTests : IntegrationTestBase
{
    [Test]
    public async Task AddAsset_CanBeValuedCountedInNetWorthChangedAndDeleted()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        ApiSession api = ApiFor(user);
        IAssetsService service = api.Get<IAssetsService>();

        // Act
        Asset added = await service.AddAssetAsync(Home(today.AddDays(-30)), CancellationToken);
        Asset valued = await service.SetValueAsync(added.Id, new SetAssetValue { On = today, Value = 262_500m },
            CancellationToken);
        NetWorthHistory netWorth = await api.Get<INetWorthService>().GetNetWorthAsync(null, CancellationToken);
        Asset removed = await service.RemoveValueAsync(added.Id, today, CancellationToken);
        Asset updated = await service.UpdateAssetAsync(added.Id,
            new SaveAsset { Name = "Flat", Kind = AssetKind.Property, RemindEveryMonths = 6 }, CancellationToken);
        await service.DeleteAssetAsync(added.Id, CancellationToken);
        List<Asset> afterDelete = await service.GetAssetsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(valued.Values).Count().IsEqualTo(2);
            await Assert.That(netWorth.Points[^1].NetWorth).IsEqualTo(262_500m);
            await Assert.That(netWorth.Breakdown.Single().Kind).IsEqualTo(NetWorthItemKind.Asset);
            await Assert.That(removed.Value).IsEqualTo(250_000m);
            await Assert.That(updated.Name).IsEqualTo("Flat");
            await Assert.That(updated.RemindEveryMonths).IsEqualTo(6);
            await Assert.That(afterDelete).IsEmpty();
        }
    }

    [Test]
    public async Task AddAsset_Invalid_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IAssetsService service = ApiFor(user).Get<IAssetsService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.AddAssetAsync(new NewAsset { Name = "Home" }, CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AddAsset_NameTheyAlreadyHave_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IAssetsService service = ApiFor(user).Get<IAssetsService>();
        await service.AddAssetAsync(Home(new DateOnly(2026, 1, 1)), CancellationToken);

        // Act
        NameTakenException? exception = await Assert.ThrowsAsync<NameTakenException>(() =>
            service.AddAssetAsync(Home(new DateOnly(2026, 6, 1)), CancellationToken));

        // Assert
        await Assert.That(exception!.Message).IsEqualTo("You already have an asset called Home");
    }

    [Test]
    public async Task SetValue_AfterToday_IsRefusedWithTheRule()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IAssetsService service = ApiFor(user).Get<IAssetsService>();
        Asset added = await service.AddAssetAsync(Home(new DateOnly(2026, 1, 1)), CancellationToken);
        DateOnly tomorrow = DateOnly.FromDateTime(DateTime.Now).AddDays(2);

        // Act
        RuleBrokenException? exception = await Assert.ThrowsAsync<RuleBrokenException>(() =>
            service.SetValueAsync(added.Id, new SetAssetValue { On = tomorrow, Value = 1m }, CancellationToken));

        // Assert
        await Assert.That(exception!.Message).IsEqualTo("An asset's value can't be for a day after today.");
    }

    [Test]
    public async Task GetAsset_OfAnotherUser_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser owner = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        Asset theirs = await ApiFor(owner).Get<IAssetsService>()
            .AddAssetAsync(Home(new DateOnly(2026, 1, 1)), CancellationToken);

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            ApiFor(other).Get<IAssetsService>().GetAssetAsync(theirs.Id, CancellationToken));
    }

    [Test]
    public async Task Assets_AreStoredEncryptedAndReadBack()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        Asset added = await ApiFor(user).Get<IAssetsService>()
            .AddAssetAsync(Home(new DateOnly(2026, 1, 1)), CancellationToken);

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        string storedName = await context.Database
            .SqlQueryRaw<string>("SELECT \"Name\" AS \"Value\" FROM \"Assets\" WHERE \"Id\" = {0}", added.Id)
            .SingleAsync(CancellationToken);
        string storedValues = await context.Database
            .SqlQueryRaw<string>("SELECT \"Values\"::text AS \"Value\" FROM \"Assets\" WHERE \"Id\" = {0}", added.Id)
            .SingleAsync(CancellationToken);
        DomainAsset loaded = await context.Assets.SingleAsync(x => x.Id == added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(storedName).DoesNotContain("Home");
            await Assert.That(storedValues).DoesNotContain("250000");
            await Assert.That(loaded.Name).IsEqualTo("Home");
            await Assert.That(loaded.Latest.Value).IsEqualTo(250_000m);
            await Assert.That(loaded.Latest.On).IsEqualTo(new DateOnly(2026, 1, 1));
        }
    }

    private static NewAsset Home(DateOnly valuedOn) => new()
    {
        Name = "Home",
        Kind = AssetKind.Property,
        Value = 250_000m,
        ValuedOn = valuedOn,
        RemindEveryMonths = 3
    };
}
