using System.Text;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Reviews;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Reviews;

public class ReviewNoticesTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private readonly INotifier _notifier = Substitute.For<INotifier>();
    private readonly IReviewService _reviewService = Substitute.For<IReviewService>();

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        _notifier.IsWantedAsync(Arg.Any<NotificationKind>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _reviewService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ReviewSamples.October());
        _reviewService.GetYearAsync(Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(ReviewSamples.Year2026());
    }

    [Test]
    public async Task Notify_MorningAfterTheMonthEnded_SendsItsReviewWithThePdf()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        await NotifyAtAsync(new DateTime(2026, 11, 3, 8, 0, 0, DateTimeKind.Utc));

        // Assert
        using (Assert.Multiple())
        {
            await _reviewService.Received(1).GetMonthAsync(2026, 10, Arg.Any<CancellationToken>());
            await _notifier.Received(1).NotifyWithExtrasAsync(NotificationKind.MonthlyReview,
                "monthly-review:20261001", "October: £20.00 under budget, net worth up £1,050.00",
                "Your October review is ready",
                "£2,400.00 came in and £2,100.00 went out. 1 thing is worth a look.", "MonthlyReview?month=2026-10",
                Arg.Is<NotificationExtras>(x => IsReviewPdf(x) && x.Data != null &&
                    x.Figures.Any(f => f.Label == "Garden" && f.Value == "£645.50 of £600.00 spent, £45.50 over")),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Notify_BeforeSevenInTheMorning_WaitsForALaterSync()
    {
        // Act
        await NotifyAtAsync(new DateTime(2026, 11, 3, 6, 59, 0, DateTimeKind.Utc));

        // Assert
        await AssertNothingSentAsync();
    }

    [Test]
    public async Task Notify_LongerThanAWeekAfterTheMonthEnded_SendsNothing()
    {
        // Act
        await NotifyAtAsync(new DateTime(2026, 11, 8, 8, 0, 0, DateTimeKind.Utc));

        // Assert
        await AssertNothingSentAsync();
    }

    [Test]
    public async Task Notify_NotWanted_DoesNotWorkTheReviewOut()
    {
        // Arrange
        _notifier.IsWantedAsync(Arg.Any<NotificationKind>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        // Act
        await NotifyAtAsync(new DateTime(2026, 11, 3, 8, 0, 0, DateTimeKind.Utc));

        // Assert
        using (Assert.Multiple())
        {
            await _reviewService.DidNotReceiveWithAnyArgs().GetMonthAsync(0, 0, CancellationToken.None);
            await AssertNothingSentAsync();
        }
    }

    [Test]
    public async Task Notify_SecondOfJanuary_SendsTheCalendarYearsReviewWithThePdf()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        await NotifyAtAsync(new DateTime(2027, 1, 2, 8, 0, 0, DateTimeKind.Utc));

        // Assert
        using (Assert.Multiple())
        {
            await _reviewService.Received(1).GetYearAsync(2026, false, Arg.Any<CancellationToken>());
            await _notifier.Received(1).NotifyWithExtrasAsync(NotificationKind.YearInReview, "year-review:20260101",
                "2026: £28,800.00 in, £25,200.00 out, 1 goal reached", "Your 2026 in review is ready",
                Arg.Any<string>(), "YearInReview?year=2026&taxYear=false",
                Arg.Is<NotificationExtras>(x =>
                    x.Attachments.Count == 1 && x.Attachments[0].FileName == "fintrack-review-2026.pdf"),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Notify_ByTaxYearOn7April_SendsTheTaxYearsReview()
    {
        // Arrange
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            NotificationSettings settings = new(Scenario.UserMappings[Username]);
            settings.ChangeYearInReview(byTaxYear: true);
            context.NotificationSettings.Add(settings);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        await NotifyAtAsync(new DateTime(2027, 4, 7, 8, 0, 0, DateTimeKind.Utc));

        // Assert
        await _notifier.Received(1).NotifyWithExtrasAsync(NotificationKind.YearInReview, "year-review:20260406",
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), "YearInReview?year=2026&taxYear=true",
            Arg.Is<NotificationExtras>(x => x.Attachments.Single().FileName == "fintrack-review-2026-2027-tax-year.pdf"),
            Arg.Any<CancellationToken>());
        await _reviewService.Received(1).GetYearAsync(2026, true, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_ByTaxYearOnSecondOfJanuary_SendsNoYearReview()
    {
        // Arrange
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            NotificationSettings settings = new(Scenario.UserMappings[Username]);
            settings.ChangeYearInReview(byTaxYear: true);
            context.NotificationSettings.Add(settings);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        await NotifyAtAsync(new DateTime(2027, 1, 2, 8, 0, 0, DateTimeKind.Utc));

        // Assert
        await _reviewService.DidNotReceiveWithAnyArgs().GetYearAsync(0, false, CancellationToken.None);
    }

    private static bool IsReviewPdf(NotificationExtras extras) =>
        extras.Attachments is [{ FileName: "fintrack-review-2026-10.pdf", ContentType: "application/pdf" } file] &&
        Encoding.ASCII.GetString(file.Content.Span[..5]) == "%PDF-";

    private async Task AssertNothingSentAsync() =>
        await _notifier.DidNotReceiveWithAnyArgs().NotifyWithExtrasAsync(default, null!, null!, null!, null!, null,
            null!, CancellationToken.None);

    private Task NotifyAtAsync(DateTime utcNow) =>
        new ReviewNotices(CurrentUserFor(Username), DbContextFactory, NullLogger<ReviewNotices>.Instance,
            new FixedTimeProvider(utcNow), _reviewService, _notifier).NotifyAsync(CancellationToken);
}
