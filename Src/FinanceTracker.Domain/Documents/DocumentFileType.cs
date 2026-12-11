namespace FinanceTracker.Domain.Documents;

/// <summary>
/// What kind of file a document is, worked out from its content, see <see cref="DocumentFiles.Detect"/>.
/// </summary>
public enum DocumentFileType
{
    /// <summary>
    /// A JPEG photo.
    /// </summary>
    Jpeg = 1,

    /// <summary>
    /// A PNG image, e.g. a screenshot.
    /// </summary>
    Png = 2,

    /// <summary>
    /// A WebP image.
    /// </summary>
    WebP = 3,

    /// <summary>
    /// A HEIC photo, as iPhones take them.
    /// </summary>
    Heic = 4,

    /// <summary>
    /// A PDF, e.g. an emailed document.
    /// </summary>
    Pdf = 5
}
