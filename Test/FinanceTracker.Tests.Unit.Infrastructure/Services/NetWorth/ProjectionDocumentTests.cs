using System.Text;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Tests.Unit.Shared;
using QuestPDF.Fluent;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.NetWorth;

public class ProjectionDocumentTests
{
    [Test]
    public async Task GeneratePdf_WithAHomeAPayoffAndAWhatIf_LaysOut()
    {
        // Arrange
        using CultureScope culture = new();
        ProjectionWhatIf whatIf = new() { ExtraMonthlySaving = -50m, YearsLater = 1 };

        // Act
        byte[] pdf = new ProjectionDocument(Projection(), whatIf, new DateOnly(2026, 12, 21)).GeneratePdf();

        // Assert
        await Assert.That(Encoding.ASCII.GetString(pdf, 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    [Arguments(true, false)]
    [Arguments(false, true)]
    public async Task GeneratePdf_NothingToProject_StillLaysOut(bool needsBornIn, bool isPastTargetAge)
    {
        // Arrange
        using CultureScope culture = new();
        NetWorthProjection projection = new()
        {
            NeedsBornIn = needsBornIn, IsPastTargetAge = isPastTargetAge, TargetAge = 67
        };

        // Act
        byte[] pdf = new ProjectionDocument(projection, ProjectionWhatIf.None, new DateOnly(2026, 12, 21))
            .GeneratePdf();

        // Assert
        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    /// <summary>
    /// From 36 to 67 a year at a time, a home counted and a car loan paid off on the way.
    /// </summary>
    internal static NetWorthProjection Projection()
    {
        List<ProjectionPoint> points = [];

        for (int age = 36; age <= 67; age++)
        {
            decimal middle = 50_000m + ((age - 36) * 11_000m);

            points.Add(new ProjectionPoint
            {
                On = new DateOnly(1990 + age, 6, 1), Age = age, Low = middle * 0.8m, Middle = middle,
                High = middle * 1.3m, WithoutHome = middle - 40_000m
            });
        }

        return new NetWorthProjection
        {
            Settings = new ProjectionSettings
            {
                BornIn = new DateOnly(1990, 6, 1),
                GrowthRates =
                [
                    new ProjectionGrowthRate { Kind = AssetKind.Pension, Rate = 5m, Swing = 10m },
                    new ProjectionGrowthRate { Kind = AssetKind.Cash }
                ],
                Goal = new ProjectionGoal { Amount = 350_000m, Age = 60, LeavesHomeOut = true },
                Withdrawals =
                [
                    new ProjectionWithdrawal { Name = "Deposit", Amount = 20_000m, Age = 40 },
                    new ProjectionWithdrawal
                    {
                        Name = "Tax-free cash", Amount = 40_000m, Age = 70, TakenFrom = AssetKind.Pension,
                        IsKeptAsCash = true
                    }
                ]
            },
            TargetAge = 67,
            MonthlySaving = 640m,
            MonthlyIntoAssets = 350m,
            WorkedOutSaving = 640m,
            WorkedOutMonths = 12,
            RangeInTen = 8,
            GoalInTen = 7,
            HasHome = true,
            Points = points,
            Breakdown = new ProjectionBreakdown
            {
                Today = 50_000m, PaidIntoAssets = 130_000m, Growth = 90_000m, DebtsPaidOff = 160_000m, Withdrawn = 30_000m,
                End = 400_000m
            },
            Payoffs = [new ProjectionPayoff { Name = "Car loan", On = new DateOnly(2029, 12, 1) }]
        };
    }
}
