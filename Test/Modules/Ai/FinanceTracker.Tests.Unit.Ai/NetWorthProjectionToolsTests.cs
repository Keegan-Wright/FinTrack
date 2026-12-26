using System.Text.Json;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Ai;

public class NetWorthProjectionToolsTests : AiToolTestBase
{
    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();

    public NetWorthProjectionToolsTests()
    {
        Services.AddSingleton(_netWorthService);
    }

    [Test]
    public async Task GetNetWorthProjection_GivesTheTargetAgeEveryFiveYearsAndWhatsPaidOff()
    {
        // Arrange
        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(Projection());

        // Act
        JsonElement projection = await CallAsync("get_net_worth_projection");

        // Assert
        List<int> ages = projection.GetProperty("ages").EnumerateArray()
            .Select(static x => x.GetProperty("age").GetInt32())
            .ToList();

        JsonElement paidOff = projection.GetProperty("paidOff")[0];

        using (Assert.Multiple())
        {
            await Assert.That(projection.GetProperty("atTargetAge").GetProperty("middle").GetDecimal())
                .IsEqualTo(400_000m);

            await Assert.That(projection.GetProperty("withoutHome").GetDecimal()).IsEqualTo(150_000m);
            await Assert.That(projection.GetProperty("monthlyIntoAssets").GetDecimal()).IsEqualTo(350m);

            await Assert.That(projection.GetProperty("breakdown").GetProperty("paidIntoAssets").GetDecimal())
                .IsEqualTo(50_000m);

            await Assert.That(ages).IsEquivalentTo([55, 60, 65, 67], CollectionOrdering.Matching);
            await Assert.That(paidOff.GetProperty("name").GetString()).IsEqualTo("Car loan");
            await Assert.That(paidOff.GetProperty("age").GetInt32()).IsEqualTo(57);
            await Assert.That(projection.GetProperty("savingFrom").GetString()).Contains("last 12 months");
            await Assert.That(projection.GetProperty("link").GetString()).EndsWith("/NetWorth/ahead");
        }
    }

    [Test]
    public async Task GetNetWorthProjection_WithPlans_GivesTheChanceAndTheWithdrawalsAhead()
    {
        // Arrange, one withdrawal at an age already passed
        NetWorthProjection projection = Projection(goalInTen: 7);
        projection.Settings.Goal = new ProjectionGoal { Amount = 350_000m, Age = 60, LeavesHomeOut = true };

        projection.Settings.Withdrawals =
        [
            new ProjectionWithdrawal { Name = "Car", Amount = 9_000m, Age = 50 },
            new ProjectionWithdrawal { Name = "Tax-free cash", Amount = 40_000m, Age = 58, IsKeptAsCash = true }
        ];

        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(projection);

        // Act
        JsonElement result = await CallAsync("get_net_worth_projection");

        // Assert
        JsonElement goal = result.GetProperty("goal");
        List<JsonElement> withdrawals = result.GetProperty("withdrawals").EnumerateArray().ToList();

        using (Assert.Multiple())
        {
            await Assert.That(result.GetProperty("note").GetString()).Contains("8 in 10 simulated runs");
            await Assert.That(goal.GetProperty("chance").GetString()).IsEqualTo("About 7 in 10");
            await Assert.That(goal.GetProperty("withoutHome").GetBoolean()).IsTrue();
            await Assert.That(withdrawals).HasSingleItem();
            await Assert.That(withdrawals[0].GetProperty("name").GetString()).IsEqualTo("Tax-free cash");
        }
    }

    [Test]
    public async Task GetNetWorthProjection_WithAWhatIf_PassesItOn()
    {
        // Arrange
        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(Projection());

        // Act
        await CallAsync("get_net_worth_projection", new { extraMonthlySaving = 200m, yearsLater = -2 });

        // Assert
        await _netWorthService.Received(1).GetProjectionAsync(
            Arg.Is<ProjectionWhatIf>(static x => x.ExtraMonthlySaving == 200m && x.YearsLater == -2),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetNetWorthProjection_TooManyYears_RefusesWithoutLooking()
    {
        // Act
        JsonElement refusal = await CallAsync("get_net_worth_projection", new { yearsLater = 31 });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(refusal.GetProperty("problem").GetString()).Contains("yearsLater within 30");

            await _netWorthService.DidNotReceive().GetProjectionAsync(Arg.Any<ProjectionWhatIf>(),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task GetNetWorthProjection_NotSaidWhenBorn_SaysToSetItUp()
    {
        // Arrange
        _netWorthService.GetProjectionAsync(Arg.Any<ProjectionWhatIf>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthProjection { NeedsBornIn = true, TargetAge = 67 });

        // Act
        JsonElement projection = await CallAsync("get_net_worth_projection");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(projection.GetProperty("note").GetString()).Contains("set it up");
            await Assert.That(projection.TryGetProperty("atTargetAge", out _)).IsFalse();
        }
    }

    /// <summary>
    /// From 55 to 67, a home counted and a car loan paid off at 57.
    /// </summary>
    private static NetWorthProjection Projection(int? goalInTen = null)
    {
        List<ProjectionPoint> points = [];

        for (int age = 55; age <= 67; age++)
        {
            decimal middle = 400_000m - ((67 - age) * 20_000m);

            points.Add(new ProjectionPoint
            {
                Age = age, Low = middle - 50_000m, Middle = middle, High = middle + 50_000m,
                WithoutHome = middle - 250_000m
            });
        }

        return new NetWorthProjection
        {
            Settings = new ProjectionSettings { BornIn = new DateOnly(1971, 6, 1) },
            TargetAge = 67,
            MonthlySaving = 640m,
            MonthlyIntoAssets = 350m,
            Breakdown = new ProjectionBreakdown { Today = 160_000m, PaidIntoAssets = 50_000m, End = 400_000m },
            WorkedOutSaving = 640m,
            WorkedOutMonths = 12,
            RangeInTen = 8,
            GoalInTen = goalInTen,
            HasHome = true,
            Points = points,
            Payoffs = [new ProjectionPayoff { Name = "Car loan", On = new DateOnly(2028, 12, 1) }]
        };
    }
}
