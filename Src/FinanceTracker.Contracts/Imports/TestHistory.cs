#if DEBUG
namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// The Debug page's test history, the user's own history copied back for testing reports that compare years. Debug
/// builds only.
/// </summary>
public static class TestHistory
{
    /// <summary>
    /// What each account's copy is called in the user's imports, so later copies leave it out and it can be removed.
    /// </summary>
    public const string FileName = "Test history copy.csv";

    /// <summary>
    /// How many years before today the copies go back to.
    /// </summary>
    public const int Years = 2;
}
#endif
