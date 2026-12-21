using FinanceTracker.Client.Components.NetWorth;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;

namespace FinanceTracker.Tests.Unit.Client.NetWorth;

public class ProjectionTextTests
{
    [Test]
    public async Task Range_SaysTheBandAtTheEnd()
    {
        // Arrange
        using CultureScope culture = new();
        NetWorthProjection projection = new()
        {
            BandPoints = 2,
            Points = [new ProjectionPoint { Low = 310_000m, Middle = 400_000m, High = 520_000m }]
        };

        // Act
        string range = ProjectionText.Range(projection);

        // Assert
        await Assert.That(range).IsEqualTo("£310,000 to £520,000 with growth 2 points either way");
    }

    [Test]
    [Arguments(250.0, null, 0, "The figure you gave")]
    [Arguments(null, null, 0, "Nothing to work it out from yet")]
    [Arguments(null, 640.0, 1, "Worked out from your last month")]
    [Arguments(null, 640.0, 12, "Worked out from your last 12 months")]
    public async Task SavingSource_SaysWhereTheSavingComesFrom(double? given, double? workedOut, int months,
        string expected)
    {
        // Arrange
        NetWorthProjection projection = new()
        {
            Settings = new ProjectionSettings { MonthlySaving = (decimal?)given },
            WorkedOutSaving = (decimal?)workedOut,
            WorkedOutMonths = months
        };

        // Act
        string source = ProjectionText.SavingSource(projection);

        // Assert
        await Assert.That(source).IsEqualTo(expected);
    }

    [Test]
    [Arguments(200.0, 2, "£200.00 more a month, 2 years later")]
    [Arguments(-50.0, -1, "£50.00 less a month, 1 year earlier")]
    [Arguments(0.0, 3, "3 years later")]
    public async Task WhatIf_SaysWhatChanges(double extra, int years, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string? whatIf = ProjectionText.WhatIf((decimal)extra, years);

        // Assert
        await Assert.That(whatIf).IsEqualTo(expected);
    }

    [Test]
    public async Task WhatIf_None_IsNull() =>
        await Assert.That(ProjectionText.WhatIf(0, 0)).IsNull();

    [Test]
    public async Task PaidOff_SaysTheMonthAndAge()
    {
        // Arrange
        using CultureScope culture = new();
        ProjectionPayoff payoff = new() { Name = "Car loan", On = new DateOnly(2029, 12, 1) };

        // Act
        string paidOff = ProjectionText.PaidOff(payoff, new DateOnly(1990, 6, 1));

        // Assert
        await Assert.That(paidOff).IsEqualTo("Paid off Dec 2029, at 39");
    }

    [Test]
    [Arguments(AssetKind.Cash, "Cash and accounts")]
    [Arguments(AssetKind.Pension, "Pension")]
    public async Task RateLabel_NamesTheKind(AssetKind kind, string expected) =>
        await Assert.That(ProjectionText.RateLabel(kind)).IsEqualTo(expected);
}
