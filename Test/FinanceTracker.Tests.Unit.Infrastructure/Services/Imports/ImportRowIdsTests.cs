using FinanceTracker.Contracts.Imports;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportRowIdsTests
{
    [Test]
    public async Task For_TheSameRowsInAnotherFile_AreTheSameIds()
    {
        // Arrange, the second file starts a day later and runs a day longer
        List<ImportRow> first = [Row(13, "COFFEE SHOP"), Row(14, "COFFEE SHOP"), Row(14, "COFFEE SHOP")];
        List<ImportRow> second = [Row(14, "COFFEE SHOP"), Row(14, "COFFEE SHOP"), Row(15, "BOOK SHOP")];

        // Act
        List<string> firstIds = ImportRowIds.For(first);
        List<string> secondIds = ImportRowIds.For(second);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(secondIds.Take(2)).IsEquivalentTo(firstIds.Skip(1));
            await Assert.That(firstIds[1]).IsNotEqualTo(firstIds[2]);

            await Assert.That(firstIds).All().Satisfy(static x => x.StartsWith(ImportRowIds.Prefix,
                StringComparison.Ordinal), static x => x.IsTrue());
        }
    }

    private static ImportRow Row(int day, string description) =>
        new() { Line = 1, Date = new DateOnly(2026, 12, day), Description = description, Amount = -3.50m };
}
