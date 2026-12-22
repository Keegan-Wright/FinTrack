using FinanceTracker.Contracts.Auth;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupAdminNoticesTests : InfrastructureTestBase
{
    private const string Admin = "admin";
    private const string OtherAdmin = "other-admin";
    private const string LockedAdmin = "locked-admin";
    private const string User = "user";

    private static readonly DateTime FailingSince = new(2026, 12, 14, 3, 0, 5, DateTimeKind.Utc);

    private readonly INotifier _notifier = Substitute.For<INotifier>();
    private readonly List<Guid> _toldAs = [];
    private ServiceProvider _services = null!;

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Admin))
            .Do(s => s.UserScenario.WithRole(Admin, FinTrackRoles.Admin))
            .Do(s => s.UserScenario.WithUser(OtherAdmin))
            .Do(s => s.UserScenario.WithRole(OtherAdmin, FinTrackRoles.Admin))
            .Do(s => s.UserScenario.WithUser(LockedAdmin))
            .Do(s => s.UserScenario.WithRole(LockedAdmin, FinTrackRoles.Admin))
            .Do(s => s.UserScenario.WithLockedByAdmin(LockedAdmin))
            .Do(s => s.UserScenario.WithUser(User));

        _services = new ServiceCollection().AddSingleton(_notifier).BuildServiceProvider();
    }

    [After(Test)]
    public ValueTask TearDownAsync() => _services.DisposeAsync();

    [Test]
    public async Task NotifyAsync_TellsEachAdminTheyHaventLocked()
    {
        // Act
        await CreateSubject().NotifyAsync(FailingSince, "pg_restore couldn't read the dump.", CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_toldAs).IsEquivalentTo([Id(Admin), Id(OtherAdmin)]);

            await _notifier.Received(2).NotifyAsync(NotificationKind.BackupFailed, "backup-failed:20261214030005",
                "Backups need attention",
                Arg.Is<string>(x => x.StartsWith("pg_restore couldn't read the dump.", StringComparison.Ordinal)),
                "Backups", Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task NotifyAsync_OneAdminFails_StillTellsTheOthers()
    {
        // Arrange, the first admin's notification throws
        int calls = 0;

        _notifier.NotifyAsync(default, default!, default!, default!, default, default).ReturnsForAnyArgs(_ =>
        {
            calls++;
            if (calls == 1)
            {
                throw new InvalidOperationException("Placeholder failure");
            }

            return Task.FromResult(true);
        });

        // Act
        await CreateSubject().NotifyAsync(FailingSince, "The backup failed.", CancellationToken);

        // Assert
        await _notifier.ReceivedWithAnyArgs(2).NotifyAsync(default, default!, default!, default!, default, default);
    }

    private BackupAdminNotices CreateSubject()
    {
        IUserScopeFactory userScopeFactory = Substitute.For<IUserScopeFactory>();

        userScopeFactory.CreateUserScope(Arg.Any<Guid>()).Returns(call =>
        {
            _toldAs.Add(call.Arg<Guid>());
            return _services.CreateAsyncScope();
        });

        return new BackupAdminNotices(DbContextFactory, userScopeFactory,
            new CapturingLogger<BackupAdminNotices>());
    }

    private Guid Id(string username) => Scenario.UserMappings[username];
}
