namespace FinanceTracker.Tests.Integration;

/// <summary>
/// The repository, for tests that write files into it rather than beside themselves.
/// </summary>
public static class RepositoryFolder
{
    /// <summary>
    /// Its root, the folder holding the solution.
    /// </summary>
    public static string Root()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FinanceTracker.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("The repository root wasn't found.");
    }
}
