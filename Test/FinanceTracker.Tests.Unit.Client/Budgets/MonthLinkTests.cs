using FinanceTracker.Contracts.Budgets;

namespace FinanceTracker.Tests.Unit.Client.Budgets;

public class MonthLinkTests
{
    private static readonly DateOnly Latest = new(2026, 11, 1);

    [Test]
    public async Task Write_GivesTheMonth() =>
        await Assert.That(MonthLink.Write(2026, 5)).IsEqualTo("?month=2026-05");

    [Test]
    [Arguments("2026-05", 2026, 5)]
    [Arguments("2030-01", 2026, 11)]
    public async Task Read_IsTheMonthNoLaterThanTheLatest(string value, int year, int month) =>
        await Assert.That(MonthLink.Read(value, Latest)).IsEqualTo(new DateOnly(year, month, 1));

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("May")]
    [Arguments("2026-13")]
    public async Task Read_NotAMonth_IsNone(string? value) =>
        await Assert.That(MonthLink.Read(value, Latest)).IsNull();
}
