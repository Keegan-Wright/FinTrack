using FinanceTracker.Contracts.Imports;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class QifImportReaderTests : UnitTestBase
{
    private const string Bank = """
        !Account
        NExample current
        TBank
        ^
        !Type:Bank
        D12/25'26
        T-12.50
        PCOFFEE SHOP
        MCard purchase
        N101
        ^
        D1/ 5'27
        T1,500.00
        PEXAMPLE LTD
        LSalary
        ^
        !Type:Invst
        D1/6'27
        NBuy
        YEXAMPLE FUND
        T100.00
        ^
        """;

    [Test]
    public async Task Read_ReadsTheBankTransactionsAndSkipsTheRest()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        // Act
        ImportReading reading = QifImportReader.Read(Bank, null);

        // Assert
        await Assert.That(reading.Rows.Select(static x => (x.Line, x.Date, x.Description, x.Amount, x.Reference)))
            .IsEquivalentTo(
            [
                (1, new DateOnly(2026, 12, 25), "COFFEE SHOP Card purchase", -12.50m, "101"),
                (2, new DateOnly(2027, 1, 5), "EXAMPLE LTD", 1500.00m, (string?)null)
            ]);
    }

    [Test]
    public async Task Read_ADayPastThe12thSecond_ReadsMonthFirstEvenWhereDaysGoFirst()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        // Act
        ImportReading reading = QifImportReader.Read(Bank, null);

        // Assert
        await Assert.That(reading.Options!.DateFormat).IsEqualTo("M/d/yy");
    }

    [Test]
    public async Task Read_ASplit_CountsItsWholeAmount()
    {
        // Arrange
        string text = """
            !Type:CCard
            D03/01/2027
            T-30.00
            PSUPERMARKET
            SGroceries
            $-20.00
            SHousehold
            $-10.00
            ^
            """;

        // Act
        ImportReading reading = QifImportReader.Read(text, new ImportOptions { DateFormat = "dd/MM/yyyy" });

        // Assert
        await Assert.That(reading.Rows.Select(static x => (x.Date, x.Amount)))
            .IsEquivalentTo([(new DateOnly(2027, 1, 3), -30.00m)]);
    }

    [Test]
    public async Task Read_MoneyOutWrittenAsPositive_TurnsItRound()
    {
        // Arrange
        string text = """
            !Type:CCard
            D03/01/2027
            T30.00
            PSUPERMARKET
            ^
            """;

        // Act
        ImportReading reading = QifImportReader.Read(text,
            new ImportOptions { DateFormat = "dd/MM/yyyy", MoneyOutIsPositive = true });

        // Assert
        await Assert.That(reading.Rows.Single().Amount).IsEqualTo(-30.00m);
    }
}
