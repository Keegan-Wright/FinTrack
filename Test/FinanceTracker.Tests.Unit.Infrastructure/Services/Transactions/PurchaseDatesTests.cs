using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Transactions;

/// <summary>
/// The last day to return something bought and its warranty's end, and the reminders before them.
/// </summary>
public class PurchaseDatesTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Bought = new(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly BoughtOn = DateOnly.FromDateTime(Bought);

    private readonly INotifier _notifier = Substitute.For<INotifier>();

    [Before(Test)]
    public async Task SeedAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("kettle", "main", Details("ELECTRICALS", -49.99m)))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "main", Details("SALARY", 2_000m)));

    [Test]
    public async Task ChangePurchaseDatesAsync_MoneyOut_KeepsAndShowsThem()
    {
        // Act
        Transaction changed = await Transactions().ChangePurchaseDatesAsync(Scenario.TransactionMappings["kettle"],
            new ChangePurchaseDates { ReturnBy = BoughtOn.AddDays(30), WarrantyUntil = BoughtOn.AddYears(2) },
            CancellationToken);

        Transaction read = await Transactions().GetAllTransactionsAsync(new FilterTransactions(), CancellationToken)
            .SingleAsync(x => x.TransactionId == changed.TransactionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.ReturnBy).IsEqualTo(BoughtOn.AddDays(30));
            await Assert.That(changed.WarrantyUntil).IsEqualTo(BoughtOn.AddYears(2));
            await Assert.That(read.ReturnBy).IsEqualTo(BoughtOn.AddDays(30));
            await Assert.That(read.WarrantyUntil).IsEqualTo(BoughtOn.AddYears(2));
        }
    }

    [Test]
    public async Task ChangePurchaseDatesAsync_MoneyIn_Throws()
    {
        // Act and assert
        await Assert.ThrowsAsync<DomainRuleException>(() => Transactions().ChangePurchaseDatesAsync(
            Scenario.TransactionMappings["pay"], new ChangePurchaseDates { ReturnBy = BoughtOn.AddDays(30) },
            CancellationToken));
    }

    [Test]
    public async Task ChangePurchaseDatesAsync_AnotherPersonsTransaction_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername));

        // Act and assert
        await Assert.ThrowsAsync<NotFoundException>(() => Transactions(OtherUsername).ChangePurchaseDatesAsync(
            Scenario.TransactionMappings["kettle"], new ChangePurchaseDates { ReturnBy = BoughtOn.AddDays(30) },
            CancellationToken));
    }

    [Test]
    public async Task Notify_ReturnByWithin3Days_SaysSoOnceForThatDay()
    {
        // Arrange
        using CultureScope culture = new();
        DateOnly returnBy = new(2026, 11, 5);
        await DatesAsync(returnBy, null);

        // Act
        await Notices().NotifyAsync(CancellationToken);

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.ReturnWindowCloses,
            $"return-by:{Scenario.TransactionMappings["kettle"]:N}:20261105",
            "Last day to return £49.99 at ELECTRICALS is in 3 days",
            "Last day to return what you bought at ELECTRICALS is in 3 days",
            "Bought on 30 October, to return by 5 November. If you're keeping it, mark this read.",
            Arg.Is<string>(x => x.StartsWith("Transactions#", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_WarrantyEndingWithinAMonth_SaysSoOnceForThatDay()
    {
        // Arrange
        using CultureScope culture = new();
        await DatesAsync(null, new DateOnly(2026, 12, 2));

        // Act
        await Notices().NotifyAsync(CancellationToken);

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.WarrantyEnds,
            $"warranty-ends:{Scenario.TransactionMappings["kettle"]:N}:20261202",
            "Warranty on £49.99 at ELECTRICALS ends on 2 December",
            "Warranty on what you bought at ELECTRICALS ends on 2 December",
            "Bought on 30 October. Check it still works while it's covered.", Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    [Arguments(2026, 11, 6, 2026, 12, 3)]
    [Arguments(2026, 11, 1, 2026, 11, 1)]
    public async Task Notify_DatesFurtherOffOrPassed_SaysNothing(int returnYear, int returnMonth, int returnDay,
        int warrantyYear, int warrantyMonth, int warrantyDay)
    {
        // Arrange
        await DatesAsync(new DateOnly(returnYear, returnMonth, returnDay),
            new DateOnly(warrantyYear, warrantyMonth, warrantyDay));

        // Act
        await Notices().NotifyAsync(CancellationToken);

        // Assert
        await Assert.That(_notifier.ReceivedCalls()).IsEmpty();
    }

    private async Task DatesAsync(DateOnly? returnBy, DateOnly? warrantyUntil) =>
        await Transactions().ChangePurchaseDatesAsync(Scenario.TransactionMappings["kettle"],
            new ChangePurchaseDates { ReturnBy = returnBy, WarrantyUntil = warrantyUntil }, CancellationToken);

    private static TransactionDetails Details(string description, decimal amount) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Type = amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            Category = "PURCHASE",
            Amount = amount,
            OccurredAt = Bought,
            IsPending = false
        };

    private TransactionsService Transactions(string username = Username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<TransactionsService>.Instance,
            new FixedTimeProvider(Now, TimeZoneInfo.Utc), new AccountScope(CurrentUserFor(username)));

    private PurchaseDateNotices Notices() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<PurchaseDateNotices>.Instance,
            new FixedTimeProvider(Now, TimeZoneInfo.Utc), _notifier);
}
