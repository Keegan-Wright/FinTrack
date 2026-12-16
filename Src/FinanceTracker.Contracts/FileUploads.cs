namespace FinanceTracker.Contracts;

/// <summary>
/// How big a file sent to the app can be, a document or a file to import.
/// </summary>
public static class FileUploads
{
    /// <summary>
    /// The largest a file can be, 10 MB.
    /// </summary>
    public const long MaxSize = 10 * 1024 * 1024;

    /// <summary>
    /// <see cref="MaxSize"/> as the user reads it.
    /// </summary>
    public const string MaxSizeText = "10 MB";

    /// <summary>
    /// The largest request carrying a file, with room past <see cref="MaxSize"/> so one just under it isn't cut off.
    /// </summary>
    public const long MaxRequestSize = MaxSize + (64 * 1024);

    /// <summary>
    /// What the user is told when a file is bigger than <see cref="MaxSize"/>.
    /// </summary>
    public const string TooBig = $"A file can be up to {MaxSizeText}.";
}
