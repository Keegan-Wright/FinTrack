using System.Text;

namespace FinanceTracker.Domain.Documents;

/// <summary>
/// The files a document can be, told apart by how each kind starts rather than by its name, which anyone can change.
/// </summary>
public static class DocumentFiles
{
    /// <summary>
    /// The largest a document can be, 10 MB.
    /// </summary>
    public const long MaxSize = 10 * 1024 * 1024;

    /// <summary>
    /// How many documents one transaction can have.
    /// </summary>
    public const int MaxPerTransaction = 10;

    // A HEIC file is an ISO media file, a box naming its brand 4 bytes in, then the brand and those it's compatible
    // with
    private static readonly byte[] FileTypeBox = "ftyp"u8.ToArray();

    // The brands of HEIC photos, and of the image containers HEIC photos are also written as. AVIF uses the same
    // containers, so those two only count with a HEIC brand among the compatible ones
    private static readonly string[] HeicBrands = ["heic", "heix", "heim", "heis", "hevc", "hevx"];
    private static readonly string[] ContainerBrands = ["mif1", "msf1"];

    /// <summary>
    /// The kind of file <paramref name="content"/> is, from its first bytes, null when it isn't one a document can be.
    /// </summary>
    /// <param name="content">The file's content, or at least its first 64 bytes.</param>
    public static DocumentFileType? Detect(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return DocumentFileType.Jpeg;
        }

        if (content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return DocumentFileType.Png;
        }

        if (content.Length >= 12 && content.StartsWith("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8))
        {
            return DocumentFileType.WebP;
        }

        if (content.StartsWith("%PDF-"u8))
        {
            return DocumentFileType.Pdf;
        }

        if (IsHeic(content))
        {
            return DocumentFileType.Heic;
        }

        return null;
    }

    /// <summary>
    /// The media type a kind of file is served as, e.g. <c>image/jpeg</c>.
    /// </summary>
    /// <param name="type">The kind of file.</param>
    public static string ContentType(DocumentFileType type) => type switch
    {
        DocumentFileType.Jpeg => "image/jpeg",
        DocumentFileType.Png => "image/png",
        DocumentFileType.WebP => "image/webp",
        DocumentFileType.Heic => "image/heic",
        DocumentFileType.Pdf => "application/pdf",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    /// <summary>
    /// The extension a kind of file is saved with, e.g. <c>.jpg</c>.
    /// </summary>
    /// <param name="type">The kind of file.</param>
    public static string Extension(DocumentFileType type) => type switch
    {
        DocumentFileType.Jpeg => ".jpg",
        DocumentFileType.Png => ".png",
        DocumentFileType.WebP => ".webp",
        DocumentFileType.Heic => ".heic",
        DocumentFileType.Pdf => ".pdf",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    /// <summary>
    /// Whether <paramref name="content"/> is a HEIC photo, an ISO media file whose brand is HEIC's, or for a plain
    /// image container one of the brands it's compatible with.
    /// </summary>
    /// <param name="content">The file's first bytes.</param>
    private static bool IsHeic(ReadOnlySpan<byte> content)
    {
        if (content.Length < 16 || !content[4..8].SequenceEqual(FileTypeBox))
        {
            return false;
        }

        int boxSize = (content[0] << 24) | (content[1] << 16) | (content[2] << 8) | content[3];
        string brand = Brand(content[8..12]);

        if (HeicBrands.Contains(brand))
        {
            return true;
        }

        if (!ContainerBrands.Contains(brand))
        {
            return false;
        }

        // The compatible brands follow the brand and its 4 byte version, to the end of the box
        int end = Math.Min(boxSize, content.Length);

        for (int offset = 16; offset + 4 <= end; offset += 4)
        {
            if (HeicBrands.Contains(Brand(content.Slice(offset, 4))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A 4 byte brand as text, e.g. <c>heic</c>.
    /// </summary>
    /// <param name="bytes">The brand's bytes.</param>
    private static string Brand(ReadOnlySpan<byte> bytes) => Encoding.ASCII.GetString(bytes);
}
