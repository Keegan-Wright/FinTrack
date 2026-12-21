using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Forecasting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ForecastSettings = FinanceTracker.Domain.Forecasting.ForecastSettings;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// Tells the current user when their cash flow forecast goes below nothing before payday.
/// </summary>
/// <remarks>
/// Works from the forecast the dashboard shows, so what's said matches it. Said once each time it goes below, and
/// said again only after a forecast that doesn't, see <see cref="ForecastSettings.RecordForecast"/>.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class ForecastNotices : ServiceBase<ForecastNotices>, ISyncNotices
{
    /// <summary>
    /// Where the forecast is shown.
    /// </summary>
    public const string ForecastLink = "Forecast";

    private readonly IForecastService _forecastService;
    private readonly INotifier _notifier;
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="forecastService">Gives the forecast.</param>
    /// <param name="notifier">Raises notifications.</param>
    /// <param name="timeProvider">The clock.</param>
    public ForecastNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ForecastNotices> logger,
        IForecastService forecastService, INotifier notifier, TimeProvider timeProvider)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _forecastService = forecastService;
        _notifier = notifier;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        CashFlowForecast forecast = await _forecastService.GetForecastAsync(cancellationToken);

        DateTime? wentBelowAt = await RecordAsync(forecast, cancellationToken);

        if (wentBelowAt is not { } since || forecast.FirstBelowZeroOn is not { } firstBelow)
        {
            return;
        }

        await _notifier.NotifyWithAmountsAsync(NotificationKind.ForecastBelowZero, Key(since),
            $"Forecast to go below {NoticeText.Money(0)} on {NoticeText.Day(firstBelow)}",
            "Your money is forecast to run short before payday", Message(forecast), ForecastLink, cancellationToken);
    }

    /// <summary>
    /// Which time it went below, so each is said once.
    /// </summary>
    /// <param name="since">When it went below.</param>
    public static string Key(DateTime since) => $"forecast-below-zero:{since:yyyyMMddHHmmss}";

    /// <summary>
    /// Records whether the forecast goes below nothing, saved before telling them so a failure part way leaves it said
    /// at most once.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>When it went below, when it's only just gone below, otherwise null.</returns>
    private async Task<DateTime?> RecordAsync(CashFlowForecast forecast, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Nothing to record for a user with no settings whose forecast is fine
        bool hasSettings = await context.ForecastSettings.OwnedBy(UserId).AnyAsync(cancellationToken);

        if (!hasSettings && !forecast.GoesBelowZero)
        {
            return null;
        }

        ForecastSettings settings = await ForecastSettingsFor.UserAsync(context, UserId, cancellationToken);
        bool wentBelow = settings.RecordForecast(forecast.GoesBelowZero, _timeProvider.UtcNow);
        await context.SaveChangesAsync(cancellationToken);

        return wentBelow ? settings.BelowZeroSince : null;
    }

    /// <summary>
    /// How low it goes and when, e.g. <c>Your spending accounts are forecast to be at -£150.00 on 21 December, before
    /// payday on 25 December.</c>
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    private static string Message(CashFlowForecast forecast)
    {
        string amount = NoticeText.Money(forecast.LowestSpendableBalance);

        string lowest =
            $"Your spending accounts are forecast to be at {amount} on {NoticeText.Day(forecast.LowestSpendableOn)}";

        if (forecast.NextPayday is { } payday)
        {
            return $"{lowest}, before payday on {NoticeText.Day(payday)}.";
        }

        return $"{lowest}, before the end of the month.";
    }
}
