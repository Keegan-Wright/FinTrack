using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class PostgresClientTests : UnitTestBase
{
    [Test]
    public async Task GetVersionAsync_NotInstalled_SaysToInstallTheClientTools()
    {
        // Arrange
        PostgresClient subject = new($"pg_dump-not-installed-{Guid.NewGuid():N}", []);

        // Act & Assert
        await Assert.That(() => subject.GetVersionAsync(CancellationToken))
            .Throws<BackupFailedException>()
            .WithMessageContaining("isn't installed");
    }

    [Test]
    public async Task DumpAsync_NotInstalled_SaysToInstallTheClientTools()
    {
        // Arrange
        PostgresClient subject = new($"pg_dump-not-installed-{Guid.NewGuid():N}", []);

        // Act & Assert
        await Assert.That(() => subject.DumpAsync("Host=localhost;Username=placeholder;Database=placeholder",
                "00000003-00000002-1", Stream.Null, CancellationToken))
            .Throws<BackupFailedException>()
            .WithMessageContaining("isn't installed");
    }

    [Test]
    public async Task ListAsync_NotInstalled_SaysToInstallTheClientTools()
    {
        // Arrange
        PostgresClient subject = new($"not-installed-{Guid.NewGuid():N}", []);

        // Act & Assert
        await Assert.That(() => subject.ListAsync(Stream.Null, CancellationToken))
            .Throws<BackupFailedException>()
            .WithMessageContaining("isn't installed");
    }
}
