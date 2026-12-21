using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Reviews;
using FinanceTracker.Ai.Reviews;
using FinanceTracker.Ai.Services;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.AI;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

[Category("AiModule")]
public class AiReviewSummaryServiceTests : AiChatTestBase
{
    private readonly IReviewService _reviewService = Substitute.For<IReviewService>();

    private readonly ScriptedChatClient _scriptedChatClient =
        new(new ChatResponse(new ChatMessage(ChatRole.Assistant, "  October went well.  ")));

    [Before(Test)]
    public void SetUp()
    {
        Provider.Client = _scriptedChatClient;
        _reviewService.GetMonthAsync(2026, 10, Arg.Any<CancellationToken>()).Returns(October());
        _reviewService.GetYearAsync(2026, true, Arg.Any<CancellationToken>()).Returns(new YearInReview
        {
            Start = new DateOnly(2026, 4, 6), End = new DateOnly(2027, 4, 5), IsTaxYear = true, MoneyIn = 28800m,
            Inflation = new ReviewInflation { BillsPercent = 4.2m },
            AssetCosts = [new ReviewAssetCost { AssetId = Guid.NewGuid(), Name = "Car", Total = 1240m }]
        });
    }

    [Test]
    public async Task Write_Month_GivesTheModelTheFiguresButNoTransactions()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        AiReviewSummary summary = await Subject().WriteAsync(new WriteReviewSummary { Year = 2026, Month = 10 },
            CancellationToken);

        // Assert
        string figures = _scriptedChatClient.Requests.Single()[1].Text;
        using (Assert.Multiple())
        {
            await Assert.That(summary.Text).IsEqualTo("October went well.");
            await Assert.That(summary.Model).IsEqualTo(Model);
            await Assert.That(_scriptedChatClient.Requests.Single()[0].Role).IsEqualTo(ChatRole.System);
            await Assert.That(_scriptedChatClient.Requests.Single()[0].Text).Contains("GBP (£)");
            await Assert.That(figures).Contains("\"moneyIn\":2400");
            await Assert.That(figures).Contains("Eating out");
            await Assert.That(figures).Contains("\"spentOverAllOfIt\":1420");
            await Assert.That(figures).DoesNotContain("Sample Garage");
            await Assert.That(figures).DoesNotContain("Current account");
        }
    }

    [Test]
    public async Task Write_Year_UsesTheYearInReview()
    {
        // Act
        await Subject().WriteAsync(new WriteReviewSummary { Year = 2026, Month = 0, TaxYear = true },
            CancellationToken);

        // Assert
        string figures = _scriptedChatClient.Requests.Single()[1].Text;
        using (Assert.Multiple())
        {
            await Assert.That(figures).Contains("UK tax year");
            await Assert.That(figures).Contains("\"billsCostPercentMoreThanTheYearBefore\":4.2");
            await Assert.That(figures).Contains("\"assetRunningCosts\":[{\"asset\":\"Car\",\"costToOwn\":1240}]");
            await Assert.That(figures).DoesNotContain("usualPlaces");
        }
    }

    [Test]
    public async Task Write_ModelThatThinks_IsToldNotTo()
    {
        // Arrange
        Provider.Install(Model, thinking: true);

        // Act
        await Subject().WriteAsync(new WriteReviewSummary { Year = 2026, Month = 10 }, CancellationToken);

        // Assert
        await Assert.That(Provider.ToldToThink).IsFalse();
    }

    [Test]
    public async Task Write_ChatOff_IsRefused()
    {
        // Arrange
        Settings = McpOnly;

        // Act and assert
        await Assert.That(async () =>
                await Subject().WriteAsync(new WriteReviewSummary { Year = 2026, Month = 10 }, CancellationToken))
            .Throws<AiTurnedOffException>();
        await Assert.That(_scriptedChatClient.Requests).IsEmpty();
    }

    [Test]
    public async Task Write_AnotherAnswerOnItsWay_IsRefused()
    {
        // Arrange
        using IDisposable answer = AnswersInProgress.Start(CurrentUser.UserId);

        // Act and assert
        await Assert.That(async () =>
                await Subject().WriteAsync(new WriteReviewSummary { Year = 2026, Month = 10 }, CancellationToken))
            .Throws<AiBusyException>();
    }

    private AiReviewSummaryService Subject() =>
        new(CurrentUser, Ai(), new AiModelService(CurrentUser, ContextFactory, Provider), _reviewService, Provider,
            AnswersInProgress);

    private static MonthlyReview October() => new()
    {
        Month = new DateOnly(2026, 10, 1),
        Start = new DateOnly(2026, 10, 1),
        End = new DateOnly(2026, 10, 31),
        MoneyIn = 2400m,
        MoneyOut = 2100m,
        WorthALook =
            [new ReviewHighlight { Category = "Eating out", ThisPeriod = 180m, Average = 130m, ChangePercent = 38 }],
        OneOffBudgets =
        [
            new ReviewOneOffBudget
            {
                BudgetId = Guid.NewGuid(), Name = "Trip to Spain", StartsOn = new DateOnly(2026, 9, 26),
                EndsOn = new DateOnly(2026, 10, 9), Total = 1500m, Spent = 1420m, Left = 80m
            }
        ],
        Biggest =
        [
            new ReviewTransaction
            {
                TransactionId = Guid.NewGuid(), Description = "Sample Garage", Amount = 320m,
                On = new DateTime(2026, 10, 12, 9, 0, 0, DateTimeKind.Utc), AccountName = "Current account"
            }
        ]
    };
}
