namespace FinanceTracker.Infrastructure.Documents;

/// <summary>
/// Where documents' files are kept.
/// </summary>
/// <param name="Folder">The folder, made when the first document is added.</param>
public sealed record DocumentStorageSettings(string Folder)
{
    /// <summary>
    /// The settings from the configured folder, or a <c>FinTrack/documents</c> folder in the user's local app data when
    /// it's not set, as when running from an IDE.
    /// </summary>
    /// <param name="configured">The configured folder, null or blank for none.</param>
    public static DocumentStorageSettings From(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return new DocumentStorageSettings(configured);
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        return new DocumentStorageSettings(Path.Combine(appData, "FinTrack", "documents"));
    }
}
