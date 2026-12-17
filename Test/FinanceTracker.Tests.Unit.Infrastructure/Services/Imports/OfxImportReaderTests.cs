using FinanceTracker.Contracts.Imports;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

/// <summary>
/// OFX files shaped like the spec's examples, version 1 in SGML with its fields left unclosed and version 2 in XML.
/// </summary>
public class OfxImportReaderTests : UnitTestBase
{
    private const string Sgml = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        SECURITY:NONE
        ENCODING:USASCII
        CHARSET:1252
        COMPRESSION:NONE
        OLDFILEUID:NONE
        NEWFILEUID:NONE

        <OFX>
        <SIGNONMSGSRSV1>
        <SONRS>
        <STATUS>
        <CODE>0
        <SEVERITY>INFO
        </STATUS>
        <DTSERVER>20261215120000
        <LANGUAGE>ENG
        </SONRS>
        </SIGNONMSGSRSV1>
        <BANKMSGSRSV1>
        <STMTTRNRS>
        <TRNUID>1
        <STMTRS>
        <CURDEF>GBP
        <BANKACCTFROM>
        <BANKID>000000
        <ACCTID>00000000
        <ACCTTYPE>CHECKING
        </BANKACCTFROM>
        <BANKTRANLIST>
        <DTSTART>20261201
        <DTEND>20261215
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261203120000.000[0:GMT]
        <TRNAMT>-12.50
        <FITID>A0001
        <NAME>COFFEE SHOP
        <MEMO>CARD PURCHASE
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261205
        <TRNAMT>1500.00
        <FITID>A0002
        <NAME>EXAMPLE LTD &amp; CO
        </STMTTRN>
        </BANKTRANLIST>
        <LEDGERBAL>
        <BALAMT>1487.50
        <DTASOF>20261215
        </LEDGERBAL>
        </STMTRS>
        </STMTTRNRS>
        </BANKMSGSRSV1>
        </OFX>
        """;

    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <?OFX OFXHEADER="200" VERSION="220" SECURITY="NONE" OLDFILEUID="NONE" NEWFILEUID="NONE"?>
        <OFX>
          <CREDITCARDMSGSRSV1>
            <CCSTMTTRNRS>
              <TRNUID>1</TRNUID>
              <CCSTMTRS>
                <CURDEF>GBP</CURDEF>
                <CCACCTFROM><ACCTID>0000</ACCTID></CCACCTFROM>
                <BANKTRANLIST>
                  <STMTTRN>
                    <TRNTYPE>DEBIT</TRNTYPE>
                    <DTPOSTED>20261210</DTPOSTED>
                    <TRNAMT>-40.00</TRNAMT>
                    <FITID>C0001</FITID>
                    <PAYEE><NAME>BOOK SHOP</NAME></PAYEE>
                  </STMTTRN>
                </BANKTRANLIST>
              </CCSTMTRS>
            </CCSTMTTRNRS>
          </CREDITCARDMSGSRSV1>
        </OFX>
        """;

    [Test]
    public async Task Read_Version1_ReadsEachTransactionWithItsFieldsLeftOpen()
    {
        // Act
        ImportReading reading = OfxImportReader.Read(Sgml);

        // Assert
        await Assert.That(reading.Rows.Select(static x => (x.Line, x.Date, x.Description, x.Amount, x.Reference)))
            .IsEquivalentTo(
            [
                (1, new DateOnly(2026, 12, 3), "COFFEE SHOP CARD PURCHASE", -12.50m, (string?)"A0001"),
                (2, new DateOnly(2026, 12, 5), "EXAMPLE LTD & CO", 1500.00m, "A0002")
            ]);
    }

    [Test]
    public async Task Read_ReadsTheStatementsCurrency()
    {
        // Act
        ImportReading reading = OfxImportReader.Read(Sgml);

        // Assert
        await Assert.That(reading.Currency).IsEqualTo("GBP");
    }

    [Test]
    public async Task Read_Version2Card_ReadsThePayeesName()
    {
        // Act
        ImportReading reading = OfxImportReader.Read(Xml);

        // Assert
        await Assert.That(reading.Rows.Select(static x => (x.Date, x.Description, x.Amount, x.Reference)))
            .IsEquivalentTo([(new DateOnly(2026, 12, 10), "BOOK SHOP", -40.00m, (string?)"C0001")]);
    }

    [Test]
    public async Task Read_ATransactionThatCantBeRead_IsAProblemAndTheRestRead()
    {
        // Arrange
        string text = Sgml.Replace("<TRNAMT>-12.50", "<TRNAMT>twelve", StringComparison.Ordinal);

        // Act
        ImportReading reading = OfxImportReader.Read(text);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Rows.Select(static x => x.Reference!)).IsEquivalentTo(["A0002"]);

            await Assert.That(reading.Problems.Select(static x => (x.Line, x.Reason)))
                .IsEquivalentTo([(1, "Its amount can't be read")]);
        }
    }

    [Test]
    public async Task Read_AnEntityOrDtd_IsNeverExpanded()
    {
        // Arrange
        string text = """
            <?xml version="1.0"?>
            <!DOCTYPE OFX [<!ENTITY secret SYSTEM "file:///etc/passwd">]>
            <OFX><STMTTRN><DTPOSTED>20261201</DTPOSTED><TRNAMT>-1.00</TRNAMT><NAME>&secret;</NAME></STMTTRN></OFX>
            """;

        // Act
        ImportReading reading = OfxImportReader.Read(text);

        // Assert
        await Assert.That(reading.Rows.Single().Description).IsEqualTo("&secret;");
    }
}
