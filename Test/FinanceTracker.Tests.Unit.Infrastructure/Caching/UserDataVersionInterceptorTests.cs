using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Caching;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FinanceTracker.Tests.Unit.Infrastructure.Caching;

public class UserDataVersionInterceptorTests : InfrastructureTestBase
{
    private readonly UserDataVersions _versions = new(TimeProvider.System);

    private IDbContextFactory<FinanceTrackerContext> _contexts = null!;

    private Guid _firstUser;

    private Guid _secondUser;

    [Before(Test)]
    public async Task SetupAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser("first-user"));
        await Scenario.Do(s => s.UserScenario.WithUser("second-user"));

        _firstUser = Scenario.UserMappings["first-user"];
        _secondUser = Scenario.UserMappings["second-user"];
        _contexts = CreateDbContextFactory(new UserDataVersionInterceptor(_versions));
    }

    [Test]
    public async Task Save_UsersRow_MovesOnThatUserOnly()
    {
        // Arrange
        string firstBefore = _versions.StampFor([_firstUser]);
        string secondBefore = _versions.StampFor([_secondUser]);

        // Act
        await AddTagAsync(_firstUser);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_versions.StampFor([_firstUser])).IsNotEqualTo(firstBefore);
            await Assert.That(_versions.StampFor([_secondUser])).IsEqualTo(secondBefore);
        }
    }

    [Test]
    public async Task Save_ChangeAndDelete_MoveOnTheOwner()
    {
        // Arrange
        Guid tagId = await AddTagAsync(_firstUser);
        string beforeChange = _versions.StampFor([_firstUser]);

        // Act
        await using (FinanceTrackerContext context = await _contexts.CreateDbContextAsync(CancellationToken))
        {
            CustomClassification tag = await context.CustomClassifications.SingleAsync(x => x.Id == tagId,
                CancellationToken);

            tag.Rename("Groceries");
            await context.SaveChangesAsync(CancellationToken);
        }

        string afterChange = _versions.StampFor([_firstUser]);

        await using (FinanceTrackerContext context = await _contexts.CreateDbContextAsync(CancellationToken))
        {
            context.CustomClassifications.Remove(
                await context.CustomClassifications.SingleAsync(x => x.Id == tagId, CancellationToken));

            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(afterChange).IsNotEqualTo(beforeChange);
            await Assert.That(_versions.StampFor([_firstUser])).IsNotEqualTo(afterChange);
        }
    }

    [Test]
    public async Task Save_NothingChanged_LeavesTheVersions()
    {
        // Arrange
        string before = _versions.StampFor([_firstUser]);

        // Act
        await using (FinanceTrackerContext context = await _contexts.CreateDbContextAsync(CancellationToken))
        {
            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        await Assert.That(_versions.StampFor([_firstUser])).IsEqualTo(before);
    }

    [Test]
    public async Task Save_RowWithNoUser_MovesOnEveryone()
    {
        // Arrange
        string firstBefore = _versions.StampFor([_firstUser]);
        string secondBefore = _versions.StampFor([_secondUser]);

        // Act
        await using (FinanceTrackerContext context = await _contexts.CreateDbContextAsync(CancellationToken))
        {
            context.Roles.Add(new FinanceTrackerRole { Id = Guid.CreateVersion7(), Name = "Auditor" });
            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_versions.StampFor([_firstUser])).IsNotEqualTo(firstBefore);
            await Assert.That(_versions.StampFor([_secondUser])).IsNotEqualTo(secondBefore);
        }
    }

    [Test]
    public async Task Save_InTransaction_MovesOnAgainWhenItCommits()
    {
        // Arrange
        string before = _versions.StampFor([_firstUser]);
        string afterSave;

        // Act
        await using (FinanceTrackerContext context = await _contexts.CreateDbContextAsync(CancellationToken))
        {
            await using IDbContextTransaction transaction =
                await context.Database.BeginTransactionAsync(CancellationToken);

            context.CustomClassifications.Add(new CustomClassification(_firstUser, "Holidays"));
            await context.SaveChangesAsync(CancellationToken);
            afterSave = _versions.StampFor([_firstUser]);

            await transaction.CommitAsync(CancellationToken);
        }

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(afterSave).IsNotEqualTo(before);
            await Assert.That(_versions.StampFor([_firstUser])).IsNotEqualTo(afterSave);
        }
    }

    [Test]
    public async Task Save_InTransactionRolledBack_DoesNotMoveOnAgain()
    {
        // Arrange
        string afterSave;

        // Act
        await using (FinanceTrackerContext context = await _contexts.CreateDbContextAsync(CancellationToken))
        {
            await using IDbContextTransaction transaction =
                await context.Database.BeginTransactionAsync(CancellationToken);

            context.CustomClassifications.Add(new CustomClassification(_firstUser, "Holidays"));
            await context.SaveChangesAsync(CancellationToken);
            afterSave = _versions.StampFor([_firstUser]);

            await transaction.RollbackAsync(CancellationToken);
        }

        // Assert
        await Assert.That(_versions.StampFor([_firstUser])).IsEqualTo(afterSave);
    }

    /// <summary>
    /// Saves a new tag for <paramref name="userId"/> through the intercepted contexts.
    /// </summary>
    private async Task<Guid> AddTagAsync(Guid userId)
    {
        await using FinanceTrackerContext context = await _contexts.CreateDbContextAsync(CancellationToken);

        CustomClassification tag = new(userId, "Takeaways");
        context.CustomClassifications.Add(tag);
        await context.SaveChangesAsync(CancellationToken);

        return tag.Id;
    }
}
