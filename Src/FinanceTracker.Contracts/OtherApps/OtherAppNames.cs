namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// What the other apps are called.
/// </summary>
public static class OtherAppNames
{
    /// <summary>
    /// The app's name as the user reads it, e.g. Actual Budget.
    /// </summary>
    /// <param name="app">The app.</param>
    public static string Of(OtherApp app) => app switch
    {
        OtherApp.Actual => "Actual Budget",
        OtherApp.Firefly => "Firefly III",
        _ => "YNAB"
    };
}
