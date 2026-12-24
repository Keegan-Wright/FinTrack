using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Budgets;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Notifications;

public class BudgetNoticesTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string Account = "everyday";

    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly INotifier _notifier = Substitute.For<INotifier>();
    private int _spent;

    /// <summary>
    /// A £100 a month groceries budget from this month, no pay picked up so its months are calendar months.
    /// </summary>
    [Before(Test)]
    public async Task SetUpAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount(Account, "bank"))
            .Do(s => s.ClassificationScenario.WithClassification("groceries", Username, "Groceries"))
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId =>
                new Budget(userId, "Groceries", [Scenario.ClassificationMappings["groceries"]], [], 100m,
                    new BudgetMonth(2026, 11), RolloverMode.None)));

    [Test]
    public async Task Notify_ReachedTheWarningPercent_SaysWhatsLeft()
    {
        // Arrange
        using CultureScope culture = new();
        await SpendAsync(85m);

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.BudgetNearLimit,
            $"budget-near:{BudgetId:N}:202611",
            "Groceries has £15.00 left", "Groceries is nearly used up", "£85.00 of £100.00 spent this month.",
                BudgetNotices.BudgetsLink,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_Over_SaysByHowMuchAndNotThatItsNear()
    {
        // Arrange
        using CultureScope culture = new();
        await SpendAsync(120m);

        // Act
        await NotifyAsync();

        // Assert
        using (Assert.Multiple())
        {
            await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.BudgetOverLimit,
                $"budget-over:{BudgetId:N}:202611", "Groceries is £20.00 over", "Groceries is over budget",
                    "£120.00 of £100.00 spent this month.",
                BudgetNotices.BudgetsLink, Arg.Any<CancellationToken>());

            await _notifier.DidNotReceive().NotifyWithAmountsAsync(NotificationKind.BudgetNearLimit, Arg.Any<string>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
                    Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Notify_BelowTheWarningPercent_SaysNothing()
    {
        // Arrange
        await SpendAsync(50m);

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.DidNotReceiveWithAnyArgs().NotifyWithAmountsAsync(default, default!, default!, default!,
            default!, default,
            default);
    }

    [Test]
    public async Task Notify_TheirOwnWarningPercent_WarnsThere()
    {
        // Arrange, 85% spent but they're warned at 90%
        await SpendAsync(85m);

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            NotificationSettings settings = new(Scenario.UserMappings[Username]);
            settings.ChangeAlerts(90, NotificationSettings.DefaultBillReminderDays, null);
            context.NotificationSettings.Add(settings);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        await NotifyAsync();

        // Assert, not near, though on pace to go over
        await _notifier.DidNotReceive().NotifyWithAmountsAsync(NotificationKind.BudgetNearLimit, Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_OnPaceToGoOver_SaysWhatItsOnPaceFor()
    {
        // Arrange, £70 by the 20th of 30 days is on pace for £105
        using CultureScope culture = new();
        await SpendAsync(70m);

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.BudgetGoingOver,
            $"budget-pace:{BudgetId:N}:202611", "Groceries is on pace for £105.00", "Groceries is on pace to go over",
            "£70.00 of £100.00 spent this month. At this pace it'll be £5.00 over by the end of the month.",
            BudgetNotices.BudgetsLink, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_Near_DoesntAlsoSayItsOnPaceToGoOver()
    {
        // Arrange, 85% spent is near and on pace to go over
        await SpendAsync(85m);

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.DidNotReceive().NotifyWithAmountsAsync(NotificationKind.BudgetGoingOver, Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    [Arguments(170, NotificationKind.BudgetNearLimit, "budget-near", "Trip away has £30.00 left",
        "Trip away is nearly used up", "£170.00 of £200.00 spent.")]
    [Arguments(230, NotificationKind.BudgetOverLimit, "budget-over", "Trip away is £30.00 over",
        "Trip away is over budget", "£230.00 of £200.00 spent.")]
    public async Task Notify_RunningOneOff_IsForItsWholeTotalAndSaidOnce(decimal spent, NotificationKind kind,
        string key, string title, string titleWithoutAmounts, string message)
    {
        // Arrange, its days run over two months
        using CultureScope culture = new();
        await AddTripAsync(new DateOnly(2026, 10, 25), new DateOnly(2026, 12, 2));
        await SpendAsync(spent);

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(kind, $"{key}:{TripId:N}", title, titleWithoutAmounts,
            message, BudgetNotices.BudgetsLink, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_RunningOneOffOnPaceToGoOver_SaysByWhen()
    {
        // Arrange, £150 over 20 of 30 days is on pace for £225
        using CultureScope culture = new();
        await AddTripAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));
        await SpendAsync(150m);

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.BudgetGoingOver, $"budget-pace:{TripId:N}",
            "Trip away is on pace for £225.00", "Trip away is on pace to go over",
            "£150.00 of £200.00 spent. At this pace it'll be £25.00 over by its last day.", BudgetNotices.BudgetsLink,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_OneOffThatEndedOver_SaysNothingOfIt()
    {
        // Arrange
        await AddTripAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 10));
        await SpendAsync(230m);

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.DidNotReceive().NotifyWithAmountsAsync(Arg.Any<NotificationKind>(),
            Arg.Is<string>(x => x.Contains($"{TripId:N}")), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    private Guid BudgetId => Scenario.BudgetMappings["groceries"];

    private Guid TripId => Scenario.BudgetMappings["trip"];

    /// <summary>
    /// A £200 one-off budget covering groceries too.
    /// </summary>
    private async Task AddTripAsync(DateOnly startsOn, DateOnly endsOn) =>
        await Scenario.Do(s => s.BudgetScenario.WithBudget("trip", Username, userId =>
            new Budget(userId, "Trip away", [Scenario.ClassificationMappings["groceries"]], [],
                new OneOffBudgetDetails(startsOn, endsOn, startsOn, 200m, false))));

    /// <summary>
    /// Spends <paramref name="amount"/> on groceries earlier this month.
    /// </summary>
    private async Task SpendAsync(decimal amount)
    {
        string name = $"shop-{_spent++}";

        TransactionDetails shop = new TransactionDetailsFaker().Generate() with
        {
            Type = TransactionType.Debit,
            Category = "PURCHASE",
            Amount = -amount,
            OccurredAt = new DateTime(2026, 11, 5, 10, 0, 0, DateTimeKind.Utc),
            IsPending = false
        };

        await Scenario.Do(s => s.TransactionScenario.WithTransaction(name, Account, shop))
            .Do(s => s.TransactionScenario.WithCustomClassification(name, "groceries"));
    }

    private Task NotifyAsync()
    {
        FixedTimeProvider clock = new(Now, TimeZoneInfo.Utc);

        BudgetsService budgets = new(CurrentUserFor(Username), DbContextFactory,
            NullLogger<BudgetsService>.Instance, clock, Substitute.For<ISavingsGoalsService>(),
            ResultCache);

        return new BudgetNotices(CurrentUserFor(Username), DbContextFactory, NullLogger<BudgetNotices>.Instance,
            clock, budgets, _notifier).NotifyAsync(CancellationToken);
    }
}
