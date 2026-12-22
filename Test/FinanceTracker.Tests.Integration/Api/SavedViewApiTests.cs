using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Http;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Integration.Api;

public class SavedViewApiTests : IntegrationTestBase
{
    private const string Bills = "#period=last-3-months&tag=Bills";

    [Test]
    public async Task SaveRenamePinAndDelete_GoThroughTheApi()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ISavedViewsService service = ApiFor(user).Get<ISavedViewsService>();

        // Act
        SavedView added = await service.AddSavedViewAsync(new SaveSavedView { Name = "Joint bills", Link = Bills },
            CancellationToken);

        SavedView renamed = await service.UpdateSavedViewAsync(added.Id,
            new SaveSavedView { Name = "Bills", Link = Bills }, CancellationToken);

        SavedView pinned = await service.PinSavedViewAsync(added.Id, pinned: true, CancellationToken);
        List<SavedView> listed = await service.GetSavedViewsAsync(CancellationToken);
        SavedView unpinned = await service.PinSavedViewAsync(added.Id, pinned: false, CancellationToken);
        bool deleted = await service.DeleteSavedViewAsync(added.Id, CancellationToken);
        bool deletedAgain = await service.DeleteSavedViewAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renamed.Name).IsEqualTo("Bills");
            await Assert.That(pinned.IsPinned).IsTrue();

            await Assert.That(listed.Select(static x => (x.Name, x.Link, x.IsPinned)))
                .IsEquivalentTo([("Bills", Bills, true)]);

            await Assert.That(unpinned.IsPinned).IsFalse();
            await Assert.That(deleted).IsTrue();
            await Assert.That(deletedAgain).IsFalse();
            await Assert.That(await service.GetSavedViewsAsync(CancellationToken)).IsEmpty();
        }
    }

    [Test]
    public async Task Add_NameTaken_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ISavedViewsService service = ApiFor(user).Get<ISavedViewsService>();
        await service.AddSavedViewAsync(new SaveSavedView { Name = "Joint bills", Link = Bills }, CancellationToken);

        // Act & Assert
        await Assert.ThrowsAsync<NameTakenException>(() => service.AddSavedViewAsync(
            new SaveSavedView { Name = "Joint Bills", Link = "#tag=Food" }, CancellationToken));
    }

    [Test]
    [Arguments("", "#tag=Bills")]
    [Arguments("Bills", "tag=Bills")]
    public async Task Add_Invalid_IsABadRequest(string name, string link)
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            ApiFor(user).Get<ISavedViewsService>().AddSavedViewAsync(new SaveSavedView { Name = name, Link = link },
                CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AnotherUsersView_IsNotFound()
    {
        // Arrange
        SignedInUser owner = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();

        SavedView theirs = await ApiFor(owner).Get<ISavedViewsService>()
            .AddSavedViewAsync(new SaveSavedView { Name = "Joint bills", Link = Bills }, CancellationToken);

        ISavedViewsService service = ApiFor(other).Get<ISavedViewsService>();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(await service.GetSavedViewsAsync(CancellationToken)).IsEmpty();

            await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateSavedViewAsync(theirs.Id,
                new SaveSavedView { Name = "Mine", Link = Bills }, CancellationToken));

            await Assert.ThrowsAsync<NotFoundException>(() =>
                service.PinSavedViewAsync(theirs.Id, pinned: true, CancellationToken));

            await Assert.That(await service.DeleteSavedViewAsync(theirs.Id, CancellationToken)).IsFalse();
        }
    }

    [Test]
    public async Task Views_AreStoredEncrypted()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        SavedView added = await ApiFor(user).Get<ISavedViewsService>()
            .AddSavedViewAsync(new SaveSavedView { Name = "Joint bills", Link = Bills }, CancellationToken);

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        string storedName = await context.Database
            .SqlQueryRaw<string>("SELECT \"Name\" AS \"Value\" FROM \"SavedViews\" WHERE \"Id\" = {0}", added.Id)
            .SingleAsync(CancellationToken);

        string storedLink = await context.Database
            .SqlQueryRaw<string>("SELECT \"Link\" AS \"Value\" FROM \"SavedViews\" WHERE \"Id\" = {0}", added.Id)
            .SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(storedName).DoesNotContain("Joint");
            await Assert.That(storedLink).DoesNotContain("Bills");
        }
    }
}
