using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportNamesTests
{
    [Test]
    [Arguments("COFFEE SHOP", "Coffee Shop Ltd", true)]
    [Arguments("ABC 0123A Streami", "ABC 0123A STREAMING", true)]
    [Arguments("ABC 0123A Streami", "ABC TV", false)]
    [Arguments("CARD PAYMENT TO TESCO STORES 2041", "Tesco Stores", true)]
    [Arguments("TP RE EXAMPLEDENTAL", "exampledental", true)]
    [Arguments("CARD PAYMENT TO TESCO", "CARD PAYMENT TO SAINSBURYS", false)]
    [Arguments("DIRECT DEBIT 12345678", "DIRECT DEBIT 87654321", false)]
    [Arguments("COFFEE SHOP", "", false)]
    public async Task AreAlike_SaysWhetherTheyLookToBeTheSame(string first, string second, bool alike)
    {
        // Act
        bool result = ImportNames.AreAlike(first, second);

        // Assert
        await Assert.That(result).IsEqualTo(alike);
    }
}
