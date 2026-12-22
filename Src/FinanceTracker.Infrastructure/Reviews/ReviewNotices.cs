using System.Globalization;
using System.Text.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Reviews;
using FinanceTracker.Emails;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Notifications.Email;
using FinanceTracker.Infrastructure.Notifications.Webhooks;
using FinanceTracker.Infrastructure.PayPeriods;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;

namespace FinanceTracker.Infrastructure.Reviews;

/// <summary>
/// Sends the monthly review once a month has ended, and the year in review once a year has, after the first sync
/// of the morning.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class ReviewNotices : ServiceBase<ReviewNotices>, ISyncNotices
{
    /// <summary>
    /// The hour of the morning from which a review is sent, so it doesn't arrive overnight.
    /// </summary>
    public const int SendFromHour = 7;

    /// <summary>
    /// How many days after a month ends its review is still sent, so a review isn't sent weeks late after the app
    /// has been off.
    /// </summary>
    public const int MonthlySendDays = 7;

    /// <summary>
    /// How many days after a year ends its review is still sent.
    /// </summary>
    public const int YearlySendDays = 14;

    /// <summary>
    /// Where the monthly review is.
    /// </summary>
    public const string MonthlyLink = "MonthlyReview";

    /// <summary>
    /// Where the year in review is.
    /// </summary>
    public const string YearlyLink = "YearInReview";

    private readonly TimeProvider _timeProvider;
    private readonly IReviewService _reviewService;
    private readonly INotifier _notifier;

    /// <param name="currentUser">Who the reviews are for.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="reviewService">Works out the reviews.</param>
    /// <param name="notifier">Sends them.</param>
    public ReviewNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ReviewNotices> logger,
        TimeProvider timeProvider, IReviewService reviewService, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _reviewService = reviewService;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        if (_timeProvider.GetLocalNow().Hour < SendFromHour)
        {
            return;
        }

        await NotifyMonthAsync(cancellationToken);
        await NotifyYearAsync(cancellationToken);
    }

    /// <summary>
    /// What a monthly review is sent once under, by the day its period starts.
    /// </summary>
    /// <param name="start">The period's first day.</param>
    public static string MonthlyKey(DateOnly start) =>
        string.Create(CultureInfo.InvariantCulture, $"monthly-review:{start:yyyyMMdd}");

    /// <summary>
    /// What a year in review is sent once under, by the day the year starts.
    /// </summary>
    /// <param name="start">The year's first day.</param>
    public static string YearlyKey(DateOnly start) =>
        string.Create(CultureInfo.InvariantCulture, $"year-review:{start:yyyyMMdd}");

    /// <summary>
    /// Sends the review of the month that ended in the last <see cref="MonthlySendDays"/> days.
    /// </summary>
    private async Task NotifyMonthAsync(CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await CalendarAsync(today, cancellationToken);
        PayPeriod current = calendar.Containing(today);
        DateOnly named = new DateOnly(current.Year, current.Month, 1).AddMonths(-1);
        PayPeriod ended = calendar.Named(named.Year, named.Month);

        if (ended.End >= today || today.DayNumber - ended.End.DayNumber > MonthlySendDays)
        {
            return;
        }

        string key = MonthlyKey(ended.Start);

        if (!await _notifier.IsWantedAsync(NotificationKind.MonthlyReview, key, cancellationToken))
        {
            return;
        }

        MonthlyReview review = await _reviewService.GetMonthAsync(ended.Year, ended.Month, cancellationToken);
        byte[] pdf = new ReviewDocument(review, today, _timeProvider.LocalTimeZone).GeneratePdf();

        NotificationExtras extras = new()
        {
            Figures = MonthFigures(review),
            Attachments =
            [
                new MailAttachment(ExportFileNames.Review(ended.Year, ended.Month), "application/pdf", pdf)
            ],
            Data = JsonSerializer.SerializeToElement(review, WebhookPayload.JsonOptions)
        };

        string link = $"{MonthlyLink}{MonthLink.Write(ended.Year, ended.Month)}";

        await _notifier.NotifyWithExtrasAsync(NotificationKind.MonthlyReview, key, ReviewWording.Headline(review),
            ReviewWording.HeadlineWithoutAmounts(review), MonthMessage(review), link, extras, cancellationToken);
    }

    /// <summary>
    /// Sends the review of the year that ended in the last <see cref="YearlySendDays"/> days, the calendar year or
    /// the tax year as the user chose.
    /// </summary>
    private async Task NotifyYearAsync(CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        bool taxYear = await ByTaxYearAsync(cancellationToken);
        ReviewYear ended = ReviewYear.LastEnded(today, taxYear);

        if (today.DayNumber - ended.End.DayNumber > YearlySendDays)
        {
            return;
        }

        string key = YearlyKey(ended.Start);

        if (!await _notifier.IsWantedAsync(NotificationKind.YearInReview, key, cancellationToken))
        {
            return;
        }

        YearInReview year = await _reviewService.GetYearAsync(ended.Start.Year, taxYear, cancellationToken);
        byte[] pdf = new YearReviewDocument(year, today).GeneratePdf();

        NotificationExtras extras = new()
        {
            Figures = YearFigures(year),
            Attachments =
            [
                new MailAttachment(ExportFileNames.YearReview(ended.Start.Year, taxYear), "application/pdf", pdf)
            ],
            Data = JsonSerializer.SerializeToElement(year, WebhookPayload.JsonOptions)
        };

        string link = string.Create(CultureInfo.InvariantCulture,
            $"{YearlyLink}?year={ended.Start.Year}&taxYear={(taxYear ? "true" : "false")}");

        await _notifier.NotifyWithExtrasAsync(NotificationKind.YearInReview, key, ReviewWording.YearHeadline(year),
            $"{ReviewWording.YearTitle(year)} is ready", YearMessage(year), link, extras, cancellationToken);
    }

    /// <summary>
    /// What a monthly review says when it's sent.
    /// </summary>
    /// <param name="review">The review.</param>
    public static string MonthMessage(MonthlyReview review)
    {
        string message = $"{ReviewWording.Money(review.MoneyIn)} came in and {ReviewWording.Money(review.MoneyOut)} " +
                         "went out.";

        if (review.WorthALook.Count == 1)
        {
            return $"{message} 1 thing is worth a look.";
        }

        if (review.WorthALook.Count > 1)
        {
            return $"{message} {review.WorthALook.Count} things are worth a look.";
        }

        return message;
    }

    /// <summary>
    /// What a year in review says when it's sent.
    /// </summary>
    /// <param name="year">The year.</param>
    public static string YearMessage(YearInReview year) =>
        $"{ReviewWording.Money(year.MoneyIn)} came in and {ReviewWording.Money(year.MoneyOut)} went out over " +
        $"{ReviewWording.YearName(year)}.";

    /// <summary>
    /// The figures a monthly review's email lists.
    /// </summary>
    /// <param name="review">The review.</param>
    public static List<EmailFigure> MonthFigures(MonthlyReview review)
    {
        List<EmailFigure> figures =
        [
            new("Money in", ReviewWording.Money(review.MoneyIn)),
            new("Money out", ReviewWording.Money(review.MoneyOut)),
            new("Left over", ReviewWording.Money(review.MoneyIn - review.MoneyOut))
        ];

        if (review.Budgets.Count > 0)
        {
            figures.Add(new EmailFigure("Budgets", ReviewWording.BudgetsLeft(review.BudgetsLeft)));
        }

        foreach (ReviewOneOffBudget oneOff in review.OneOffBudgets)
        {
            figures.Add(new EmailFigure(oneOff.Name, OneOffText(oneOff)));
        }

        if (review.NetWorthEnd is { } netWorth)
        {
            figures.Add(new EmailFigure("Net worth", ReviewWording.Money(netWorth)));
        }

        foreach (ReviewHighlight highlight in review.WorthALook)
        {
            figures.Add(new EmailFigure("Worth a look", ReviewWording.Highlight(highlight)));
        }

        return figures;
    }

    /// <summary>
    /// The figures a year in review's email lists.
    /// </summary>
    /// <param name="year">The year.</param>
    public static List<EmailFigure> YearFigures(YearInReview year)
    {
        List<EmailFigure> figures =
        [
            new("Money in", ReviewWording.Money(year.MoneyIn)),
            new("Money out", ReviewWording.Money(year.MoneyOut)),
            new("Left over", ReviewWording.Money(year.MoneyIn - year.MoneyOut)),
            new("Subscriptions", ReviewWording.Money(year.Subscriptions))
        ];

        foreach (ReviewCategory category in year.BiggestCategories)
        {
            figures.Add(new EmailFigure(category.Category, ReviewWording.Money(category.Spent)));
        }

        foreach (string goal in year.GoalsReached)
        {
            figures.Add(new EmailFigure("Goal reached", goal));
        }

        foreach (string debt in year.DebtsCleared)
        {
            figures.Add(new EmailFigure("Debt paid off", debt));
        }

        foreach (ReviewOneOffBudget oneOff in year.OneOffBudgets)
        {
            figures.Add(new EmailFigure(oneOff.Name, OneOffText(oneOff)));
        }

        return figures;
    }

    /// <summary>
    /// How a one-off budget went, e.g. <c>£1,420.00 of £1,500.00 spent, £80.00 under</c>.
    /// </summary>
    /// <param name="oneOff">The budget.</param>
    private static string OneOffText(ReviewOneOffBudget oneOff) =>
        $"{ReviewWording.OneOffSpent(oneOff)}, {ReviewWording.OneOffLeft(oneOff).ToLower(CultureInfo.CurrentCulture)}";

    /// <summary>
    /// The user's pay calendar.
    /// </summary>
    private async Task<PayCalendar> CalendarAsync(DateOnly today, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);
    }

    /// <summary>
    /// Whether the user's year in review follows the tax year.
    /// </summary>
    private async Task<bool> ByTaxYearAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return await context.NotificationSettings.OwnedBy(UserId)
            .Select(static x => x.YearInReviewByTaxYear)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
