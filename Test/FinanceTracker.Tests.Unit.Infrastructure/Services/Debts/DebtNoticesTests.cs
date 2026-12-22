using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Debts;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Debts;

public class DebtNoticesTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly INotifier _notifier = Substitute.For<INotifier>();

    [Before(Test)]
    public async Task SeedUserAsync() => await Scenario.Do(s => s.UserScenario.WithUser(Username));

    [Test]
    public async Task Notify_ADealEndingWithin3Months_SaysSoOnceForThatDay()
    {
        // Arrange
        using CultureScope culture = new();
        Debt mortgage = await AddAsync("Mortgage", new DateOnly(2027, 1, 31), isMortgage: true);

        // Act
        await BuildSubject().NotifyAsync(CancellationToken);

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.MortgageDealEnds,
            $"mortgage-deal:{mortgage.Id:N}:20270131", "Mortgage's deal ends on 31 January",
            "Mortgage's deal ends on 31 January",
            "Look at new deals now, before it moves onto your lender's standard rate.", $"Debts/{mortgage.Id}",
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_ADealEndingLaterOrPassed_OrNotAMortgage_SaysNothing()
    {
        // Arrange
        await AddAsync("Later", new DateOnly(2027, 2, 1), isMortgage: true);
        await AddAsync("Passed", new DateOnly(2026, 11, 1), isMortgage: true);
        await AddAsync("No deal end", null, isMortgage: true);
        await AddAsync("Loan", null, isMortgage: false);

        // Act
        await BuildSubject().NotifyAsync(CancellationToken);

        // Assert
        await Assert.That(_notifier.ReceivedCalls()).IsEmpty();
    }

    private async Task<Debt> AddAsync(string name, DateOnly? dealEndsOn, bool isMortgage)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        Debt debt = new(Scenario.UserMappings[Username], name, "Lender", 191_000m, new DateOnly(2026, 1, 1), 4m,
            1_000m);

        if (isMortgage)
        {
            debt.MakeMortgage(dealEndsOn, null);
        }

        context.Debts.Add(debt);
        await context.SaveChangesAsync(CancellationToken);

        return debt;
    }

    private DebtNotices BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<DebtNotices>.Instance,
            new FixedTimeProvider(Now, TimeZoneInfo.Utc), _notifier);
}
