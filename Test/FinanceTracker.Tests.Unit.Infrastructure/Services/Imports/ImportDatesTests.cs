using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportDatesTests : UnitTestBase
{
    [Test]
    public async Task FormatsReading_DaysPastThe12th_OnlyReadDayFirst()
    {
        // Arrange
        using CultureScope scope = new("en-US");

        // Act
        List<string> formats = ImportDates.FormatsReading(["25/12/2026", "03/01/2027"]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(formats).Contains("dd/MM/yyyy");
            await Assert.That(formats).DoesNotContain("MM/dd/yyyy");
        }
    }

    [Test]
    [Arguments("en-GB", "dd/MM/yyyy")]
    [Arguments("en-US", "M/d/yyyy")]
    public async Task FormatsReading_WhenEitherWayReads_PutsTheAppCulturesFirst(string culture, string first)
    {
        // Arrange
        using CultureScope scope = new(culture);

        // Act
        List<string> formats = ImportDates.FormatsReading(["03/01/2027", "04/02/2027"]);

        // Assert
        await Assert.That(formats[0]).IsEqualTo(first);
    }

    [Test]
    public async Task FormatsReading_NoDays_IsEmpty()
    {
        // Act
        List<string> formats = ImportDates.FormatsReading(["", " "]);

        // Assert
        await Assert.That(formats).IsEmpty();
    }

    [Test]
    [Arguments("2026-12-25", "yyyy-MM-dd")]
    [Arguments("2026-12-25 13:45:00", "yyyy-MM-dd")]
    [Arguments("2026-12-25T13:45:00Z", "yyyy-MM-dd")]
    [Arguments("25 Dec 2026", "dd MMM yyyy")]
    [Arguments("25/12/26", "dd/MM/yy")]
    [Arguments("20261225", "yyyyMMdd")]
    public async Task TryParse_ReadsTheDayWithOrWithoutATime(string value, string format)
    {
        // Act
        bool read = ImportDates.TryParse(value, format, out DateOnly day);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read).IsTrue();
            await Assert.That(day).IsEqualTo(new DateOnly(2026, 12, 25));
        }
    }
}
