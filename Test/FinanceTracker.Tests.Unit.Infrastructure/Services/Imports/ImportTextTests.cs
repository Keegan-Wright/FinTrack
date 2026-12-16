using System.Text;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportTextTests : UnitTestBase
{
    [Test]
    public async Task Decode_Utf8WithAByteOrderMark_LeavesTheMarkOut()
    {
        // Arrange
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. "Amount,£5"u8.ToArray()];

        // Act
        string text = ImportText.Decode(bytes);

        // Assert
        await Assert.That(text).IsEqualTo("Amount,£5");
    }

    [Test]
    public async Task Decode_BytesThatArentUtf8_ReadAsWindows1252()
    {
        // Arrange, a pound sign as the single byte A3
        byte[] bytes = [.. "Amount,"u8.ToArray(), 0xA3, (byte)'5'];

        // Act
        string text = ImportText.Decode(bytes);

        // Assert
        await Assert.That(text).IsEqualTo("Amount,£5");
    }

    [Test]
    public async Task Decode_Utf16WithAByteOrderMark_Reads()
    {
        // Arrange
        byte[] bytes = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("Amount,£5")];

        // Act
        string text = ImportText.Decode(bytes);

        // Assert
        await Assert.That(text).IsEqualTo("Amount,£5");
    }

    [Test]
    [Arguments("OFXHEADER:100\nDATA:OFXSGML\n<OFX>", ImportFormat.Ofx)]
    [Arguments("<?xml version=\"1.0\"?>\n<?OFX OFXHEADER=\"200\"?>\n<OFX>", ImportFormat.Ofx)]
    [Arguments("!Type:Bank\nD25/12/2026\n^", ImportFormat.Qif)]
    [Arguments("Date,Description,Amount", ImportFormat.Csv)]
    public async Task Detect_WorksOutTheFormatFromTheContent(string text, ImportFormat expected)
    {
        // Act
        ImportFormat format = ImportFormats.Detect(text);

        // Assert
        await Assert.That(format).IsEqualTo(expected);
    }
}
