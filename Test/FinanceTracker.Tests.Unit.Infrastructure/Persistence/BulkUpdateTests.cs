namespace FinanceTracker.Tests.Unit.Infrastructure.Persistence;

/// <summary>
/// The app's code saves changes through tracked entities only. A bulk <c>ExecuteUpdate</c> writes straight to the
/// database, skipping the save interceptors, so the rows it changes would keep their old integrity tags and be refused
/// on their next load, see <c>RowIntegrity</c>. A deleted row is never loaded, but a bulk delete also skips the data
/// versions cached results are keyed on, see <c>UserDataVersionInterceptor</c>, so it's only for what no result is
/// worked out from. Raw SQL skips both.
/// </summary>
public class BulkUpdateTests
{
    /// <summary>
    /// The files that may delete in bulk, each deleting only what no cached result is worked out from.
    /// </summary>
    private static readonly string[] BulkDeletesAllowed =
    [
        // Read notifications, after a while
        Path.Combine("FinanceTracker", "BackgroundJobs", "PruneReadNotificationsAsync.cs"),
        // The user's own dashboard layout
        Path.Combine("FinanceTracker.Infrastructure", "Dashboard", "DashboardLayoutService.cs"),
        // Test notifications
        Path.Combine("FinanceTracker.Infrastructure", "Notifications", "NotificationsService.TestNotifications.cs"),
        // Recent searches
        Path.Combine("FinanceTracker.Infrastructure", "Search", "SearchService.cs"),
        // AI chats
        Path.Combine("Modules", "Ai", "FinanceTracker.Ai", "Services", "AiConversationService.cs")
    ];

    private static readonly string[] RawSql = ["ExecuteSql", "SqlRaw", "SqlInterpolated", "FromSql"];

    [Test]
    public async Task Src_NeverUsesExecuteUpdate()
    {
        // Arrange
        string src = Path.Combine(RepositoryRoot(), "Src");

        // Act
        List<string> files = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(static x => !x.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}",
                StringComparison.Ordinal))
            .ToList();

        List<string> offenders = files
            .Where(static x => File.ReadAllText(x).Contains("ExecuteUpdate", StringComparison.Ordinal))
            .Select(x => Path.GetRelativePath(src, x))
            .ToList();

        // Assert, having looked at the code at all
        using (Assert.Multiple())
        {
            await Assert.That(files.Count).IsGreaterThan(100);
            await Assert.That(offenders).IsEmpty();
        }
    }

    [Test]
    public async Task Src_DeletesInBulkOnlyWhereAllowed()
    {
        // Act
        List<string> offenders = SourceFiles()
            .Where(static x => x.Text.Contains("ExecuteDelete", StringComparison.Ordinal))
            .Select(static x => x.Path)
            .Except(BulkDeletesAllowed)
            .ToList();

        // Assert
        await Assert.That(offenders).IsEmpty();
    }

    [Test]
    public async Task Src_NeverUsesRawSqlThroughEntityFramework()
    {
        // Act
        List<string> offenders = SourceFiles()
            .Where(static x => RawSql.Any(sql => x.Text.Contains(sql, StringComparison.Ordinal)))
            .Select(static x => x.Path)
            .ToList();

        // Assert
        await Assert.That(offenders).IsEmpty();
    }

    /// <summary>
    /// Every source file under Src, migrations aside as they run before the app, by its path from Src.
    /// </summary>
    private static List<(string Path, string Text)> SourceFiles()
    {
        string src = Path.Combine(RepositoryRoot(), "Src");
        string separator = Path.DirectorySeparatorChar.ToString();

        return Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(x => !x.Contains($"{separator}obj{separator}", StringComparison.Ordinal))
            .Where(x => !x.Contains($"{separator}Migrations{separator}", StringComparison.Ordinal))
            .Select(x => (Path.GetRelativePath(src, x), File.ReadAllText(x)))
            .ToList();
    }

    // The folder holding the solution, found by walking up from the tests' build output
    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FinanceTracker.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Couldn't find the repository root.");
    }
}
