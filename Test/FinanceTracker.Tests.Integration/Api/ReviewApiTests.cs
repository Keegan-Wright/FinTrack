using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

public class ReviewApiTests : IntegrationTestBase
{
    [Test]
    public async Task Month_ThisMonth_HasOnlyTheUsersOwnSpending()
    {
        // Arrange, one payment of the user's and one of someone else's
        SignedInUser user = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        DateTime spentAt = DateTime.UtcNow.AddMinutes(-5);

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("mine", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "mine"))
            .Do(s => s.TransactionScenario.WithTransaction("mine", "main",
                new TransactionDetailsFaker().Generate() with
                {
                    Description = "MY SHOP", Type = TransactionType.Debit, Amount = -42m, OccurredAt = spentAt
                }))
            .Do(s => s.BankConnectionScenario.WithConnection("theirs", other.Username))
            .Do(s => s.BankAccountScenario.WithAccount("their main", "theirs"))
            .Do(s => s.TransactionScenario.WithTransaction("theirs", "their main",
                new TransactionDetailsFaker().Generate() with
                {
                    Description = "THEIR SHOP", Type = TransactionType.Debit, Amount = -900m, OccurredAt = spentAt
                }));

        IReviewService reviewService = ApiFor(user).Get<IReviewService>();
        DateTime now = DateTime.Now;

        // Act
        MonthlyReview review = await reviewService.GetMonthAsync(now.Year, now.Month, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(review.IsCurrent).IsTrue();
            await Assert.That(review.Biggest.Select(static x => x.Description)).Contains("MY SHOP");
            await Assert.That(review.Biggest.Select(static x => x.Description)).DoesNotContain("THEIR SHOP");
        }
    }

    [Test]
    public async Task Year_TaxYear_RunsFrom6April()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IReviewService reviewService = ApiFor(user).Get<IReviewService>();

        // Act
        YearInReview year = await reviewService.GetYearAsync(2025, taxYear: true, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.Start).IsEqualTo(new DateOnly(2025, 4, 6));
            await Assert.That(year.End).IsEqualTo(new DateOnly(2026, 4, 5));
            await Assert.That(year.IsTaxYear).IsTrue();
        }
    }
}
