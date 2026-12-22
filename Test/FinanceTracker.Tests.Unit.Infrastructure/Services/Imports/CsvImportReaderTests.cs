using FinanceTracker.Contracts.Imports;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Tests.Unit.Infrastructure.Services.Exports;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class CsvImportReaderTests : UnitTestBase
{
    [Test]
    public async Task Read_AHeaderWithTheUsualNames_GuessesTheColumns()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            Date,Description,Amount,Balance
            03/12/2026,COFFEE SHOP,-12.50,987.50
            05/12/2026,"EXAMPLE LTD, SALARY",1500.00,2487.50
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Options!.HasHeader).IsTrue();

            await Assert.That((reading.Options.Date, reading.Options.Description, reading.Options.Amount))
                .IsEqualTo((0, 1, 2));

            await Assert.That(reading.Options.DateFormat).IsEqualTo("dd/MM/yyyy");
            await Assert.That(reading.ColumnNames).IsEquivalentTo(["Date", "Description", "Amount", "Balance"]);

            await Assert.That(reading.Rows.Select(static x => (x.Line, x.Date, x.Description, x.Amount)))
                .IsEquivalentTo(
                [
                    (2, new DateOnly(2026, 12, 3), "COFFEE SHOP", -12.50m),
                    (3, new DateOnly(2026, 12, 5), "EXAMPLE LTD, SALARY", 1500.00m)
                ]);
        }
    }

    [Test]
    public async Task Read_MoneyInAndOutApartAfterAPreamble_ReadsBoth()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            "Account Name:","Example current"
            "Date","Transaction type","Description","Paid out (£)","Paid in (£)","Balance (£)"
            "03 Dec 2026","Card","COFFEE SHOP","£12.50","","£987.50"
            "05 Dec 2026","Credit","EXAMPLE LTD","","£1,500.00","£2,487.50"
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((reading.Options!.Amount, reading.Options.MoneyOut, reading.Options.MoneyIn))
                .IsEqualTo(((int?)null, 3, 4));

            await Assert.That(reading.Rows.Select(static x => (x.Date, x.Amount)))
                .IsEquivalentTo([(new DateOnly(2026, 12, 3), -12.50m), (new DateOnly(2026, 12, 5), 1500.00m)]);
        }
    }

    [Test]
    public async Task Read_AHeaderEndingInAComma_KeepsTheHeaderAndReadsDebitAndCredit()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance,
            03/12/2026,DEB,'00-00-00,12345678,COFFEE SHOP,12.50,,987.50
            05/12/2026,TFR,'00-00-00,12345678,EXAMPLE LTD,,1500.00,2487.50
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Options!.HasHeader).IsTrue();
            await Assert.That(reading.ColumnNames).Count().IsEqualTo(8);
            await Assert.That(reading.ColumnNames[4]).IsEqualTo("Transaction Description");

            await Assert.That((reading.Options.Date, reading.Options.Description, reading.Options.Amount,
                    reading.Options.MoneyOut, reading.Options.MoneyIn))
                .IsEqualTo(((int?)0, (int?)4, (int?)null, (int?)5, (int?)6));

            await Assert.That(reading.Rows.Select(static x => (x.Description, x.Amount)))
                .IsEquivalentTo([("COFFEE SHOP", -12.50m), ("EXAMPLE LTD", 1500.00m)]);

            await Assert.That(reading.Problems).IsEmpty();
        }
    }

    [Test]
    public async Task Read_NoHeaderWithDebitAndCreditApart_GuessesMoneyOutThenIn()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            03/12/2026,DEB,COFFEE SHOP ON THE HIGH STREET,12.50,,987.50
            05/12/2026,TFR,EXAMPLE LTD,,1500.00,2487.50
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((reading.Options!.Amount, reading.Options.MoneyOut, reading.Options.MoneyIn))
                .IsEqualTo(((int?)null, (int?)3, (int?)4));

            await Assert.That(reading.Rows.Select(static x => x.Amount)).IsEquivalentTo([-12.50m, 1500.00m]);
        }
    }

    [Test]
    public async Task Read_TwoDescriptionNames_TakesTheOneFilledInMost()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            Transaction ID,Date,Name,Amount,Description
            tx_1,01/11/2026,COFFEE SHOP,-8.99,
            tx_2,01/11/2026,Savings Pot,-0.01,
            tx_3,02/11/2026,EXAMPLE LTD,10.00,Rent share
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Options!.Description).IsEqualTo(2);
            await Assert.That(reading.Options.Reference).IsEqualTo(0);
            await Assert.That(reading.Rows).Count().IsEqualTo(3);
        }
    }

    [Test]
    public async Task Read_AStatusColumn_LeavesOutThosePendingOrThatDidntGoThrough()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            Type,Started Date,Description,Amount,State
            CARD_PAYMENT,01/12/2026,COFFEE SHOP,-3.50,COMPLETED
            CARD_PAYMENT,02/12/2026,BOOK SHOP,-12.00,PENDING
            CARD_PAYMENT,03/12/2026,CINEMA,-18.00,REVERTED
            CARD_PAYMENT,04/12/2026,SUPERMARKET,-45.10,
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Options!.Status).IsEqualTo(4);

            await Assert.That(reading.Rows.Select(static x => x.Description))
                .IsEquivalentTo(["COFFEE SHOP", "SUPERMARKET"]);

            await Assert.That(reading.Problems.Select(static x => (x.Line, x.Reason)))
                .IsEquivalentTo([(3, "It's still pending"), (4, "It didn't go through")]);
        }
    }

    [Test]
    public async Task Read_FinTracksOwnExport_ReadsBackWithoutChoosingColumns()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = TransactionCsvTests.Header + "\r\n" +
                      "04/10/2026,Main,COFFEE SHOP,-3.50,GBP,DEBIT,PURCHASE,Coffee,No,Not a transfer,,,,,,,,\r\n";

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        await Assert.That(reading.Rows.Select(static x => (x.Date, x.Description, x.Amount)))
            .IsEquivalentTo([(new DateOnly(2026, 10, 4), "COFFEE SHOP", -3.50m)]);
    }

    [Test]
    public async Task Read_NoHeader_GuessesFromWhatTheColumnsHold()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            2026-12-03,-12.50,COFFEE SHOP ON THE HIGH STREET
            2026-12-05,1500.00,EXAMPLE LTD SALARY
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Options!.HasHeader).IsFalse();

            await Assert.That((reading.Options.Date, reading.Options.Amount, reading.Options.Description))
                .IsEqualTo((0, 1, 2));

            await Assert.That(reading.ColumnNames).IsEquivalentTo(["Column 1", "Column 2", "Column 3"]);
            await Assert.That(reading.Rows).Count().IsEqualTo(2);
        }
    }

    [Test]
    public async Task Read_AHeaderWithNamesItDoesntKnow_GuessesThoseFromWhatTheyHold()
    {
        // Arrange
        string text = """
            When,Value,Who,Ref
            2026-12-03,-12.50,COFFEE SHOP ON THE HIGH STREET,A1
            2026-12-05,1500.00,EXAMPLE LTD SALARY,A2
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Options!.HasHeader).IsTrue();

            await Assert.That((reading.Options.Date, reading.Options.Amount, reading.Options.Description,
                    reading.Options.Reference))
                .IsEqualTo(((int?)0, (int?)1, (int?)2, (int?)3));

            await Assert.That(reading.Rows).Count().IsEqualTo(2);
        }
    }

    [Test]
    public async Task Read_ColumnsAndDayFormatGiven_ReadsByThem()
    {
        // Arrange, a card export with money out as positive, read month first
        string text = """
            When,Amount,Who
            01/02/2027,30.00,SUPERMARKET
            """;

        ImportOptions options = new()
        {
            HasHeader = true,
            Date = 0,
            Amount = 1,
            Description = 2,
            DateFormat = "MM/dd/yyyy",
            MoneyOutIsPositive = true
        };

        // Act
        ImportReading reading = CsvImportReader.Read(text, options);

        // Assert
        await Assert.That(reading.Rows.Select(static x => (x.Date, x.Description, x.Amount)))
            .IsEquivalentTo([(new DateOnly(2027, 1, 2), "SUPERMARKET", -30.00m)]);
    }

    [Test]
    public async Task Read_ALineThatCantBeRead_IsAProblemWithItsRow()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string text = """
            Date,Description,Amount
            03/12/2026,COFFEE SHOP,-12.50
            04/12/2026,BOOK SHOP,twelve
            05/12/2026,,-1.00
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Rows.Select(static x => x.Description)).IsEquivalentTo(["COFFEE SHOP"]);

            await Assert.That(reading.Problems.Select(static x => (x.Line, x.Reason)))
                .IsEquivalentTo([(3, "Its amount can't be read"), (4, "It has no description")]);
        }
    }

    [Test]
    public async Task Read_NoDayColumn_ReadsNothingButSaysWhatItHolds()
    {
        // Arrange
        string text = """
            Who,Amount
            COFFEE SHOP,-12.50
            """;

        // Act
        ImportReading reading = CsvImportReader.Read(text, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reading.Rows).IsEmpty();
            await Assert.That(reading.Problems).IsEmpty();
            await Assert.That(reading.SampleLines).Count().IsEqualTo(2);
        }
    }
}
