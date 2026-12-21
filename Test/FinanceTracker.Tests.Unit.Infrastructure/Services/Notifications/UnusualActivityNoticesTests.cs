using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Notifications;

public class UnusualActivityNoticesTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string Account = "everyday";

    /// <summary>
    /// The real time, as the database narrows encrypted dates from it.
    /// </summary>
    private static readonly DateTime Now = DateTime.UtcNow;

    private readonly INotifier _notifier = Substitute.For<INotifier>();

    [Before(Test)]
    public async Task SetUpAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount(Account, "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-1", "TRANSACTION", "Everyday", "GBP")));

    [Test]
    public async Task Notify_ChargedTwice_SaysItOnceForThePair()
    {
        // Arrange
        using CultureScope culture = new();
        DateTime paid = Now.Date.AddDays(-1).AddHours(10);
        await WithPaymentAsync("first", "STREAMCO", -9.99m, paid);
        await WithPaymentAsync("second", "STREAMCO", -9.99m, paid.AddMinutes(5));

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.PossibleDuplicate,
            $"possible-duplicate:{Scenario.TransactionMappings["first"]:N}:{Scenario.TransactionMappings["second"]:N}",
            "£9.99 to STREAMCO may have been charged twice", "A payment to STREAMCO may have been charged twice",
            $"Paid from Everyday twice on {DateOnly.FromDateTime(paid):d MMMM}. If it's right, mark this read.",
            Arg.Is<string>(x => x.StartsWith("Transactions#from=", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_BankCharge_SaysWhatWasCharged()
    {
        // Arrange
        await WithPaymentAsync("fee", "UNARRANGED OVERDRAFT FEE", -6m, Now.AddDays(-1));
        await WithPaymentAsync("shop", "CORNER SHOP", -4m, Now.AddDays(-1));

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.BankCharge,
            $"bank-charge:{Scenario.TransactionMappings["fee"]:N}", Arg.Any<string>(), "Your bank charged you",
            Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_BankChargeInAnotherCurrency_SaysItInThatCurrency()
    {
        // Arrange
        using CultureScope culture = new();
        await WithPaymentAsync("fee", "MONTHLY ACCOUNT FEE", -2.5m, Now.AddDays(-1), currency: "EUR");

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.BankCharge, Arg.Any<string>(),
            "EUR 2.50 charged by your bank", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_BillYouEndedCharging_SaysItsName()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("streaming", Username, Account, static (userId, accountId) =>
        {
            Bill bill = new(userId, accountId, "Streaming", "STREAMCO", BillFrequency.Monthly, 9.99m,
                new DateOnly(2026, 1, 1), BillSource.Manual);
            bill.EndByUser(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-20)));
            return bill;
        }));

        await WithPaymentAsync("charged", "STREAMCO", -9.99m, Now.AddDays(-1));

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.EndedBillCharged,
            $"ended-bill-charged:{Scenario.TransactionMappings["charged"]:N}", Arg.Any<string>(),
            "Streaming charged after you ended it", Arg.Any<string>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_OnlyOlderPayments_SaysNothing()
    {
        // Arrange
        DateTime old = Now.AddDays(-(TransactionNotices.LookBackDays + 3));
        await WithPaymentAsync("first", "STREAMCO", -9.99m, old);
        await WithPaymentAsync("second", "STREAMCO", -9.99m, old);
        await WithPaymentAsync("fee", "MONTHLY ACCOUNT FEE", -5m, old);

        // Act
        await NotifyAsync();

        // Assert
        await Assert.That(_notifier.ReceivedCalls()).IsEmpty();
    }

    private Task<TestingScenario> WithPaymentAsync(string name, string description, decimal amount,
        DateTime occurredAt, string currency = "GBP")
    {
        TransactionDetails details = new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Type = TransactionType.Debit,
            Category = "PURCHASE",
            ProviderClassifications = [],
            Amount = amount,
            Currency = currency,
            OccurredAt = occurredAt,
            IsPending = false,
            LabelledAsTransfer = false
        };

        return Scenario.Do(s => s.TransactionScenario.WithTransaction(name, Account, details));
    }

    private Task NotifyAsync() =>
        new UnusualActivityNotices(CurrentUserFor(Username), DbContextFactory,
            NullLogger<UnusualActivityNotices>.Instance, new FixedTimeProvider(Now, TimeZoneInfo.Utc), _notifier)
            .NotifyAsync(CancellationToken);
}
