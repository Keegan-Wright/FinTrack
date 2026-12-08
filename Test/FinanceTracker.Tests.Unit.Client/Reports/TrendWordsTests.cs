using FinanceTracker.Client.Components.Reports;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Client.Reports;

public class TrendWordsTests
{
    [Test]
    [Arguments(38, "38% above average")]
    [Arguments(-12, "12% below average")]
    [Arguments(0, "The same as average")]
    public async Task AgainstAverage_SaysWhichWayAndHowFar(int percent, string expected) =>
        await Assert.That(TrendWords.AgainstAverage(Line(percent))).IsEqualTo(expected);

    [Test]
    public async Task AgainstAverage_NothingBefore_SaysSo() =>
        await Assert.That(TrendWords.AgainstAverage(Line(null))).IsEqualTo("New, nothing spent in the months before");

    [Test]
    [Arguments(120, 90, "£30.00 more, up 33%")]
    [Arguments(60, 80, "£20.00 less, down 25%")]
    [Arguments(15, 0, "£15.00 more, nothing before")]
    [Arguments(40, 40, "The same")]
    public async Task Change_SaysHowMuchAndWhichWay(int spent, int against, string expected)
    {
        // Arrange
        using CultureScope culture = new();
        CategoryComparisonRow row = new() { Category = "Groceries", Spent = spent, AgainstSpent = against };

        // Act and assert
        await Assert.That(TrendWords.Change(row)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(1, "the month before")]
    [Arguments(3, "the 3 months before")]
    public async Task MonthsBefore_SaysHowMany(int months, string expected) =>
        await Assert.That(TrendWords.MonthsBefore(months)).IsEqualTo(expected);

    private static CategoryTrendLine Line(int? percent) => new()
    {
        Category = "Eating out", Change = percent ?? 0, ChangePercent = percent
    };
}
