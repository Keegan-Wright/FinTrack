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
            RangeInTen = 8,
            Points = [new ProjectionPoint { Low = 310_000m, Middle = 400_000m, High = 520_000m }]
        };

        // Act
        string range = ProjectionText.Range(projection);

        // Assert
        await Assert.That(range).IsEqualTo("£310,000 to £520,000 in 8 of 10 simulated runs");
    }

    [Test]
    [Arguments(0, "Less than 1 in 10")]
    [Arguments(7, "About 7 in 10")]
    [Arguments(10, "More than 9 in 10")]
    public async Task Odds_AreNeverCertain(int inTen, string expected) =>
        await Assert.That(ProjectionOdds.Text(inTen)).IsEqualTo(expected);

    [Test]
    [Arguments(60, 7, "Your home left out. About 7 in 10")]
    [Arguments(36, null, "Already passed, so left out")]
    [Arguments(70, null, "After 67, so left out")]
    public async Task GoalOutcome_SaysTheChanceOrWhyTheresNone(int age, int? inTen, string expected)
    {
        // Arrange
        NetWorthProjection projection = new()
        {
            TargetAge = 67, GoalInTen = inTen, Points = [new ProjectionPoint { Age = 36 }]
        };

        // Act
        string outcome = ProjectionText.GoalOutcome(projection,
            new ProjectionGoal { Amount = 500_000m, Age = age, LeavesHomeOut = true });

        // Assert
        await Assert.That(outcome).IsEqualTo(expected);
    }

    [Test]
    [Arguments(40, false, "Spent from pension")]
    [Arguments(40, true, "Moved from pension to cash")]
    [Arguments(70, true, "After 67, so left out")]
    public async Task WithdrawalOutcome_SaysWhereItGoes(int age, bool isKeptAsCash, string expected)
    {
        // Arrange
        NetWorthProjection projection = new() { TargetAge = 67, Points = [new ProjectionPoint { Age = 36 }] };

        ProjectionWithdrawal withdrawal = new()
        {
            Name = "Lump sum", Amount = 1m, Age = age, TakenFrom = AssetKind.Pension, IsKeptAsCash = isKeptAsCash
        };

        // Act
        string outcome = ProjectionText.WithdrawalOutcome(projection, withdrawal);

        // Assert
        await Assert.That(outcome).IsEqualTo(expected);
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
    [Arguments(2026, 12, 36.5)]
    [Arguments(2027, 6, 37.0)]
    public async Task ExactAgeOn_CountsTheMonthsSinceTheBirthday(int year, int month, double expected) =>
        await Assert.That(ProjectionText.ExactAgeOn(new DateOnly(1990, 6, 1), new DateOnly(year, month, 1)))
            .IsEqualTo((decimal)expected);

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
