using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Tests.Unit.Client.Reports;

public class InflationWordingTests
{
    [Test]
    [Arguments(100.0, 104.23, "Up 4.2%")]
    [Arguments(100.0, 99.0, "Down 1%")]
    [Arguments(100.0, 100.0, "No change")]
    public async Task Change_SaysWhichWay(double before, double now, string expected)
    {
        // Arrange
        using CultureScope culture = new();
        InflationFigure figure = new() { Before = (decimal)before, Now = (decimal)now };

        // Act and assert
        await Assert.That(InflationWording.Change(figure)).IsEqualTo(expected);
    }

    [Test]
    public async Task Prices_Bill_SaysWhenItVaries()
    {
        // Arrange
        using CultureScope culture = new();
        InflationBill steady = new()
        {
            Name = "Phone", Frequency = BillFrequency.Monthly, Before = 10.99m, Now = 12.99m
        };

        InflationBill varies = new()
        {
            Name = "Energy", Frequency = BillFrequency.Quarterly, Before = 92m, Now = 104m, VariesWithUse = true
        };

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(InflationWording.Prices(steady)).IsEqualTo("£10.99 to £12.99 a month");

            await Assert.That(InflationWording.Prices(varies))
                .IsEqualTo("About £92.00 to £104.00 a quarter, varies with use");
        }
    }

    [Test]
    public async Task Shortened_OnlyWithFewerThanTwelveMonths()
    {
        // Arrange
        using CultureScope culture = new();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(InflationWording.Shortened(Report(12))).IsNull();
            await Assert.That(InflationWording.Shortened(Report(null))).IsNull();
            await Assert.That(InflationWording.Shortened(Report(3))!).Contains("only your last 3 full months");
            await Assert.That(InflationWording.Shortened(Report(1))!).Contains("only your last full month can");
        }
    }

    [Test]
    public async Task InReview_SaysWhatThereIs()
    {
        // Arrange
        using CultureScope culture = new();
        ReviewInflation both = new() { BillsPercent = 4.2m, PlacesPercent = -1m };

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(InflationWording.InReview(null)).IsNull();
            await Assert.That(InflationWording.InReview(new ReviewInflation())).IsNull();

            await Assert.That(InflationWording.InReview(both))
                .IsEqualTo("Your bills cost 4.2% more than a year earlier, and a visit to your usual places 1% less");

            await Assert.That(InflationWording.InReview(new ReviewInflation { PlacesPercent = 0m }))
                .IsEqualTo("A visit to your usual places cost the same as a year earlier");
        }
    }

    private static InflationReport Report(int? months) => new()
    {
        From = new DateOnly(2026, 9, 1),
        To = new DateOnly(2026, 11, 30),
        EarlierFrom = new DateOnly(2025, 9, 1),
        EarlierTo = new DateOnly(2025, 11, 30),
        HistoryFrom = new DateOnly(2025, 9, 1),
        MonthsCompared = months
    };
}
