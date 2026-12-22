using System.Text;
using FinanceTracker.Domain.Documents;

namespace FinanceTracker.Tests.Unit.Domain.Documents;

[Category("Domain")]
public class DocumentFilesTests
{
    [Test]
    public async Task Detect_Jpeg_IsJpeg()
    {
        // Act
        DocumentFileType? type = DocumentFiles.Detect([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46]);

        // Assert
        await Assert.That(type).IsEqualTo(DocumentFileType.Jpeg);
    }

    [Test]
    public async Task Detect_Png_IsPng()
    {
        // Act
        DocumentFileType? type =
            DocumentFiles.Detect([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D]);

        // Assert
        await Assert.That(type).IsEqualTo(DocumentFileType.Png);
    }

    [Test]
    public async Task Detect_WebP_IsWebP()
    {
        // Act
        DocumentFileType? type = DocumentFiles.Detect("RIFF\x24\0\0\0WEBPVP8 "u8);

        // Assert
        await Assert.That(type).IsEqualTo(DocumentFileType.WebP);
    }

    [Test]
    public async Task Detect_RiffThatIsntWebP_IsNothing()
    {
        // Act, a WAV sound
        DocumentFileType? type = DocumentFiles.Detect("RIFF\x24\0\0\0WAVEfmt "u8);

        // Assert
        await Assert.That(type).IsNull();
    }

    [Test]
    public async Task Detect_Pdf_IsPdf()
    {
        // Act
        DocumentFileType? type = DocumentFiles.Detect("%PDF-1.7\n%\xE2\xE3"u8);

        // Assert
        await Assert.That(type).IsEqualTo(DocumentFileType.Pdf);
    }

    [Test]
    [Arguments("heic")]
    [Arguments("heix")]
    [Arguments("hevc")]
    public async Task Detect_HeicBrand_IsHeic(string brand)
    {
        // Act
        DocumentFileType? type = DocumentFiles.Detect(FileTypeBox(brand, "mif1", brand));

        // Assert
        await Assert.That(type).IsEqualTo(DocumentFileType.Heic);
    }

    [Test]
    public async Task Detect_ImageContainerCompatibleWithHeic_IsHeic()
    {
        // Act
        DocumentFileType? type = DocumentFiles.Detect(FileTypeBox("mif1", "miaf", "heic"));

        // Assert
        await Assert.That(type).IsEqualTo(DocumentFileType.Heic);
    }

    [Test]
    public async Task Detect_Avif_IsNothing()
    {
        // Act, the same container as HEIC but AV1 inside, which isn't offered
        DocumentFileType? type = DocumentFiles.Detect(FileTypeBox("mif1", "avif", "miaf"));

        // Assert
        await Assert.That(type).IsNull();
    }

    [Test]
    public async Task Detect_Mp4_IsNothing()
    {
        // Act
        DocumentFileType? type = DocumentFiles.Detect(FileTypeBox("isom", "isom", "mp42"));

        // Assert
        await Assert.That(type).IsNull();
    }

    [Test]
    public async Task Detect_PngNamedAsAnythingElse_IsStillPng()
    {
        // Arrange, what a file starts with is all that's looked at
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        // Act
        DocumentFileType? type = DocumentFiles.Detect(png);

        // Assert
        await Assert.That(type).IsEqualTo(DocumentFileType.Png);
    }

    [Test]
    [Arguments("<html><script>alert(1)</script>")]
    [Arguments("MZ\x90\0")]
    [Arguments("PK\x03\x04")]
    [Arguments("")]
    public async Task Detect_OtherContent_IsNothing(string start)
    {
        // Act
        DocumentFileType? type = DocumentFiles.Detect(Encoding.Latin1.GetBytes(start));

        // Assert
        await Assert.That(type).IsNull();
    }

    [Test]
    public async Task ContentTypeAndExtension_EveryType_AreKnown()
    {
        // Act & Assert
        using (Assert.Multiple())
        {
            foreach (DocumentFileType type in Enum.GetValues<DocumentFileType>())
            {
                await Assert.That(DocumentFiles.ContentType(type)).IsNotEmpty();
                await Assert.That(DocumentFiles.Extension(type)).StartsWith(".");
            }
        }
    }

    /// <summary>
    /// The start of an ISO media file, its file type box naming <paramref name="brand"/> and those it's compatible
    /// with.
    /// </summary>
    private static byte[] FileTypeBox(string brand, params string[] compatible)
    {
        int size = 16 + (4 * compatible.Length);
        List<byte> box = [0, 0, 0, (byte)size];
        box.AddRange("ftyp"u8.ToArray());
        box.AddRange(Encoding.ASCII.GetBytes(brand));
        box.AddRange([0, 0, 0, 0]);

        foreach (string other in compatible)
        {
            box.AddRange(Encoding.ASCII.GetBytes(other));
        }

        return [.. box];
    }
}
