using FinanceTracker.Contracts.Imports;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportMatcherTests
{
    private static readonly DateOnly Day = new(2026, 12, 14);

    [Test]
    public async Task Match_ARowImportedBefore_IsImportedBeforeWhateverTheDay()
    {
        // Arrange
        List<ImportRow> rows = [Row("COFFEE SHOP", -3.50m)];
        List<string> ids = ImportRowIds.For(rows);
        ExistingTransaction imported = Existing("COFFEE SHOP", -3.50m, Day, ids[0]);

        // Act
        List<ImportMatch?> matches = ImportMatcher.Match(rows, ids, [imported]);

        // Assert
        await Assert.That(matches.Single()!.Kind).IsEqualTo(ImportMatchKind.ImportedBefore);
    }

    [Test]
    public async Task Match_TwoRowsLikeOneTransaction_MatchOnlyTheNearest()
    {
        // Arrange
        List<ImportRow> rows = [Row("COFFEE SHOP", -3.50m, Day.AddDays(-2)), Row("COFFEE SHOP", -3.50m)];
        ExistingTransaction synced = Existing("Coffee Shop", -3.50m, Day);

        // Act
        List<ImportMatch?> matches = ImportMatcher.Match(rows, ImportRowIds.For(rows), [synced]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(matches[0]).IsNull();
            await Assert.That(matches[1]!.TransactionId).IsEqualTo(synced.Id);
        }
    }

    [Test]
    public async Task Match_ANameAlike_WinsOverANearerDay()
    {
        // Arrange
        List<ImportRow> rows = [Row("CARD PAYMENT TO TESCO STORES 2041", -12.00m)];
        ExistingTransaction other = Existing("Book shop", -12.00m, Day);
        ExistingTransaction tesco = Existing("Something", -12.00m, Day.AddDays(2), otherNames: ["Tesco"]);

        // Act
        List<ImportMatch?> matches = ImportMatcher.Match(rows, ImportRowIds.For(rows), [other, tesco]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(matches[0]!.TransactionId).IsEqualTo(tesco.Id);
            await Assert.That(matches[0]!.Kind).IsEqualTo(ImportMatchKind.Same);
        }
    }

    [Test]
    [Arguments(-3.50, 4)]
    [Arguments(3.50, 0)]
    public async Task Match_TooFarApartOrTheOtherWayRound_IsNew(double amount, int daysApart)
    {
        // Arrange
        List<ImportRow> rows = [Row("COFFEE SHOP", -3.50m)];
        ExistingTransaction synced = Existing("COFFEE SHOP", (decimal)amount, Day.AddDays(daysApart));

        // Act
        List<ImportMatch?> matches = ImportMatcher.Match(rows, ImportRowIds.For(rows), [synced]);

        // Assert
        await Assert.That(matches[0]).IsNull();
    }

    [Test]
    public async Task LooksReversed_MoreMatchTurnedRound_IsTrue()
    {
        // Arrange
        List<ImportRow> rows = [Row("A SHOP", 1.00m), Row("B SHOP", 2.00m), Row("C SHOP", 3.00m)];

        List<ExistingTransaction> existing =
            [Existing("A SHOP", -1.00m, Day), Existing("B SHOP", -2.00m, Day), Existing("C SHOP", -3.00m, Day)];

        List<string> ids = ImportRowIds.For(rows);
        List<ImportMatch?> matches = ImportMatcher.Match(rows, ids, existing);

        // Act
        bool reversed = ImportMatcher.LooksReversed(rows, ids, existing, matches, isCard: false);

        // Assert
        await Assert.That(reversed).IsTrue();
    }

    [Test]
    public async Task LooksReversed_OnlyOneMatchesTurnedRound_IsFalse()
    {
        // Arrange
        List<ImportRow> rows = [Row("REFUND", 1.00m), Row("B SHOP", -2.00m)];
        List<ExistingTransaction> existing = [Existing("A SHOP", -1.00m, Day)];
        List<string> ids = ImportRowIds.For(rows);
        List<ImportMatch?> matches = ImportMatcher.Match(rows, ids, existing);

        // Act
        bool reversed = ImportMatcher.LooksReversed(rows, ids, existing, matches, isCard: true);

        // Assert
        await Assert.That(reversed).IsFalse();
    }

    private static ImportRow Row(string description, decimal amount, DateOnly? day = null) =>
        new() { Line = 1, Date = day ?? Day, Description = description, Amount = amount };

    private static ExistingTransaction Existing(string description, decimal amount, DateOnly day,
        string? externalId = null, List<string>? otherNames = null) =>
        new(Guid.NewGuid(), externalId ?? $"tx-{Guid.NewGuid()}", day, amount, description, otherNames ?? []);
}
