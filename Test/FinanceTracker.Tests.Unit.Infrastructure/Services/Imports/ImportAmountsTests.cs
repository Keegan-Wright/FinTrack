using System.Globalization;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportAmountsTests : UnitTestBase
{
    [Test]
    [Arguments("12.50", "12.50")]
    [Arguments("-12.50", "-12.50")]
    [Arguments("12.50-", "-12.50")]
    [Arguments("(12.50)", "-12.50")]
    [Arguments("£1,234.56", "1234.56")]
    [Arguments("-£1,234.56", "-1234.56")]
    [Arguments("GBP 99.99", "99.99")]
    [Arguments("1.234,56", "1234.56")]
    [Arguments("12,50", "12.50")]
    [Arguments("1,234", "1234")]
    [Arguments("40.00 DR", "-40.00")]
    [Arguments("40.00CR", "40.00")]
    [Arguments(" 7 ", "7")]
    public async Task TryParse_ReadsTheUsualWaysOfWritingAnAmount(string value, string expected)
    {
        // Act
        bool read = ImportAmounts.TryParse(value, out decimal amount);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read).IsTrue();
            await Assert.That(amount).IsEqualTo(decimal.Parse(expected, CultureInfo.InvariantCulture));
        }
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("n/a")]
    [Arguments("1.2.3")]
    public async Task TryParse_SomethingThatIsntAnAmount_DoesntRead(string value)
    {
        // Act
        bool read = ImportAmounts.TryParse(value, out _);

        // Assert
        await Assert.That(read).IsFalse();
    }
}
