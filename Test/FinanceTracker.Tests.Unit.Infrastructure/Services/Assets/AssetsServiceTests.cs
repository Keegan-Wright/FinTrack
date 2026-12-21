using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Assets;

public class AssetsServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now);

    [Before(Test)]
    public async Task SeedUsersAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername));

    [Test]
    public async Task AddAssetAsync_StoresItWithItsFirstValue()
    {
        // Arrange
        AssetsService subject = BuildSubject(Username);

        // Act
        Asset added = await subject.AddAssetAsync(Home(), CancellationToken);
        Asset read = await subject.GetAssetAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.Name).IsEqualTo("Home");
            await Assert.That(read.Kind).IsEqualTo(AssetKind.Property);
            await Assert.That(read.Value).IsEqualTo(250_000m);
            await Assert.That(read.ValuedOn).IsEqualTo(new DateOnly(2026, 8, 2));
            await Assert.That(read.UpdateDueOn).IsEqualTo(new DateOnly(2026, 11, 2));
            await Assert.That(read.IsUpdateDue).IsTrue();
            await Assert.That(read.Values).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task AddAssetAsync_NameTakenInAnyCase_Throws()
    {
        // Arrange
        AssetsService subject = BuildSubject(Username);
        await subject.AddAssetAsync(Home(), CancellationToken);
        NewAsset again = Home();
        again.Name = "HOME";

        // Act, Assert
        await Assert.That(() => subject.AddAssetAsync(again, CancellationToken))
            .Throws<NameTakenException>()
            .WithMessage("You already have an asset called HOME");
    }

    [Test]
    public async Task AddAssetAsync_ValuedAfterToday_Throws()
    {
        // Arrange
        NewAsset asset = Home();
        asset.ValuedOn = Today.AddDays(1);

        // Act, Assert
        await Assert.That(() => BuildSubject(Username).AddAssetAsync(asset, CancellationToken))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task SetValueAsync_AddsToItsHistory_AndStartsTheReminderAgain()
    {
        // Arrange
        AssetsService subject = BuildSubject(Username);
        Asset added = await subject.AddAssetAsync(Home(), CancellationToken);

        // Act
        await subject.SetValueAsync(added.Id, new SetAssetValue { On = Today, Value = 262_500m }, CancellationToken);
        Asset read = await subject.GetAssetAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.Value).IsEqualTo(262_500m);

            await Assert.That(read.Values.Select(static x => x.Value)).IsEquivalentTo([250_000m, 262_500m],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(read.IsUpdateDue).IsFalse();
            await Assert.That(read.UpdateDueOn).IsEqualTo(new DateOnly(2027, 2, 2));
        }
    }

    [Test]
    public async Task RemoveValueAsync_TakesItOut_AndADayWithNoneIsNotFound()
    {
        // Arrange
        AssetsService subject = BuildSubject(Username);
        Asset added = await subject.AddAssetAsync(Home(), CancellationToken);
        await subject.SetValueAsync(added.Id, new SetAssetValue { On = Today, Value = 262_500m }, CancellationToken);

        // Act
        Asset afterwards = await subject.RemoveValueAsync(added.Id, Today, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(afterwards.Value).IsEqualTo(250_000m);

            await Assert.That(() => subject.RemoveValueAsync(added.Id, Today, CancellationToken))
                .Throws<NotFoundException>();

            await Assert.That(() => subject.RemoveValueAsync(added.Id, added.ValuedOn, CancellationToken))
                .Throws<DomainRuleException>();
        }
    }

    [Test]
    public async Task UpdateAssetAsync_ChangesItsNameKindAndReminder()
    {
        // Arrange
        AssetsService subject = BuildSubject(Username);
        Asset added = await subject.AddAssetAsync(Home(), CancellationToken);

        // Act
        Asset updated = await subject.UpdateAssetAsync(added.Id,
            new SaveAsset { Name = "Flat", Kind = AssetKind.Other, RemindEveryMonths = null }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updated.Name).IsEqualTo("Flat");
            await Assert.That(updated.Kind).IsEqualTo(AssetKind.Other);
            await Assert.That(updated.RemindEveryMonths).IsNull();
            await Assert.That(updated.IsUpdateDue).IsFalse();
        }
    }

    [Test]
    public async Task UpdateAssetAsync_AddedEachMonth_KeepsIt()
    {
        // Arrange
        AssetsService subject = BuildSubject(Username);
        Asset added = await subject.AddAssetAsync(Home(), CancellationToken);

        // Act
        Asset updated = await subject.UpdateAssetAsync(added.Id,
            new SaveAsset { Name = "Pension", Kind = AssetKind.Pension, AddedEachMonth = 350m }, CancellationToken);

        // Assert
        await Assert.That(updated.AddedEachMonth).IsEqualTo(350m);
    }

    [Test]
    public async Task AnotherUsersAsset_IsNotFound()
    {
        // Arrange
        Asset theirs = await BuildSubject(OtherUsername).AddAssetAsync(Home(), CancellationToken);
        AssetsService subject = BuildSubject(Username);

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(await subject.GetAssetsAsync(CancellationToken).ToListAsync(CancellationToken)).IsEmpty();
            await Assert.That(() => subject.GetAssetAsync(theirs.Id, CancellationToken)).Throws<NotFoundException>();

            await Assert.That(() => subject.DeleteAssetAsync(theirs.Id, CancellationToken))
                .Throws<NotFoundException>();

            await Assert.That(() => subject.SetValueAsync(theirs.Id, new SetAssetValue { On = Today, Value = 1m },
                CancellationToken)).Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task DeleteAssetAsync_RemovesIt()
    {
        // Arrange
        AssetsService subject = BuildSubject(Username);
        Asset added = await subject.AddAssetAsync(Home(), CancellationToken);

        // Act
        await subject.DeleteAssetAsync(added.Id, CancellationToken);

        // Assert
        await Assert.That(await subject.GetAssetsAsync(CancellationToken).ToListAsync(CancellationToken)).IsEmpty();
    }

    private static NewAsset Home() => new()
    {
        Name = "Home",
        Kind = AssetKind.Property,
        Value = 250_000m,
        ValuedOn = new DateOnly(2026, 8, 2),
        RemindEveryMonths = 3
    };

    private AssetsService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<AssetsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));
}
