using FinanceTracker.Client.Components.Reports;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Reports.Groups;

namespace FinanceTracker.Tests.Unit.Client.Reports;

public class TagGroupFiguresTests
{
    private static readonly TagGroupSplit Split = new() { Needs = 50, Wants = 30, Savings = 20 };

    [Test]
    [Arguments(500, 25)]
    [Arguments(333.33, 17)]
    [Arguments(2500, 125)]
    public async Task ShareOfMoneyIn_IsAWholePercent(double amount, int expected) =>
        await Assert.That(TagGroupFigures.ShareOfMoneyIn(Month(moneyIn: 2000m), (decimal)amount))
            .IsEqualTo(expected);

    [Test]
    public async Task ShareOfMoneyIn_NothingCameIn_IsNone() =>
        await Assert.That(TagGroupFigures.ShareOfMoneyIn(Month(moneyIn: 0m), 100m)).IsNull();

    [Test]
    public async Task AmountAndAim_AreEachGroups()
    {
        // Arrange
        TagGroupReportMonth month = Month(moneyIn: 2000m);

        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(TagGroupFigures.Amount(month, TagGroup.Need)).IsEqualTo(1m);
            await Assert.That(TagGroupFigures.Amount(month, TagGroup.Want)).IsEqualTo(2m);
            await Assert.That(TagGroupFigures.Amount(month, TagGroup.Savings)).IsEqualTo(3m);
            await Assert.That(TagGroupFigures.Aim(Split, TagGroup.Need)).IsEqualTo(50);
            await Assert.That(TagGroupFigures.Aim(Split, TagGroup.Want)).IsEqualTo(30);
            await Assert.That(TagGroupFigures.Aim(Split, TagGroup.Savings)).IsEqualTo(20);
        }
    }

    [Test]
    public async Task SplitText_IsWrittenAsUsual() =>
        await Assert.That(TagGroupFigures.SplitText(Split)).IsEqualTo("50/30/20");

    private static TagGroupReportMonth Month(decimal moneyIn) => new()
    {
        Year = 2026,
        MonthNumber = 10,
        Start = new DateOnly(2026, 10, 1),
        End = new DateOnly(2026, 10, 31),
        MoneyIn = moneyIn,
        Needs = 1m,
        Wants = 2m,
        Savings = 3m,
        Other = 0m
    };
}
