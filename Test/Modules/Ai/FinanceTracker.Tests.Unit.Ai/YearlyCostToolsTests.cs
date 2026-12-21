using System.Text.Json;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.YearlyCosts;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class YearlyCostToolsTests : AiToolTestBase
{
    private readonly IYearlyCostsService _yearlyCostsService = Substitute.For<IYearlyCostsService>();

    public YearlyCostToolsTests() => Services.AddSingleton(_yearlyCostsService);

    [Test]
    public async Task YearlyCosts_GivesEachWithWhatToPutAsideAndTheTotal()
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        _yearlyCostsService.GetYearlyCostsAsync(Arg.Any<CancellationToken>())
            .Returns(new Contracts.YearlyCosts.YearlyCosts
            {
                SetAsidePerMonth = 387.83m,
                Costs =
                [
                    new YearlyCost
                    {
                        Source = YearlyCostSource.Event, Name = "TV licence", Amount = 174.50m,
                        NextOn = new DateOnly(2027, 2, 1), TimesAYear = 1, SetAsidePerMonth = 174.50m
                    },
                    new YearlyCost
                    {
                        Source = YearlyCostSource.Bill, Name = "Car insurance", Amount = 640m,
                        NextOn = new DateOnly(2027, 3, 21), TimesAYear = 1, SetAsidePerMonth = 213.33m,
                        SavingsGoalId = Guid.NewGuid(), SavingsGoalName = "Car insurance", Saved = 0m
                    }
                ]
            });

        // Act
        JsonElement result = await CallAsync("get_yearly_costs");

        // Assert
        JsonElement[] costs = [.. result.GetProperty("costs").EnumerateArray()];

        using (Assert.Multiple())
        {
            await Assert.That(result.GetProperty("setAsidePerMonth").GetDecimal()).IsEqualTo(387.83m);
            await Assert.That(result.GetProperty("currency").GetString()).IsEqualTo("GBP");
            await Assert.That(result.GetProperty("link").GetString()).EndsWith("/Bills");
            await Assert.That(costs[0].GetProperty("name").GetString()).IsEqualTo("TV licence");
            await Assert.That(costs[0].GetProperty("kind").GetString()).IsEqualTo("Event");
            await Assert.That(costs[1].GetProperty("nextOn").GetString()).IsEqualTo("2027-03-21");
            await Assert.That(costs[1].GetProperty("savingsGoal").GetString()).IsEqualTo("Car insurance");
        }
    }

    [Test]
    public async Task YearlyCosts_None_SaysSoAndWhereToAddOne()
    {
        // Arrange
        _yearlyCostsService.GetYearlyCostsAsync(Arg.Any<CancellationToken>())
            .Returns(new Contracts.YearlyCosts.YearlyCosts());

        // Act
        JsonElement result = await CallAsync("get_yearly_costs");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.GetProperty("costs").GetArrayLength()).IsEqualTo(0);
            await Assert.That(result.GetProperty("note").GetString()).Contains("add a yearly cost on the Bills page");
        }
    }
}
