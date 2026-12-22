using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Common.UnusualActivity;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.UnusualActivity;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.UnusualActivity;

public class UnusualActivityReaderTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string Account = "everyday";

    /// <summary>
    /// The real time, as the database narrows encrypted dates from it.
    /// </summary>
    private static readonly DateTime Now = DateTime.UtcNow;

    private static readonly DateOnly Today = DateOnly.FromDateTime(Now);

    [Before(Test)]
    public async Task SetUpAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount(Account, "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-1", "TRANSACTION", "Everyday", "GBP")));

    [Test]
    public async Task GetUnusual_FindsEachKind_NewestFirst()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("streaming", Username, Account, static (userId, accountId) =>
        {
            Bill bill = new(userId, accountId, "Streaming", "STREAMCO", BillFrequency.Monthly, 9.99m,
                new DateOnly(2026, 1, 1), BillSource.Manual);
            bill.EndByUser(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60)));
            return bill;
        }));

        DateTime paid = Now.Date.AddDays(-10).AddHours(10);
        await WithPaymentAsync("first", "CORNER CAFE", -3.5m, paid);
        await WithPaymentAsync("second", "CORNER CAFE", -3.5m, paid.AddMinutes(5));
        await WithPaymentAsync("fee", "UNARRANGED OVERDRAFT FEE", -6m, Now.Date.AddDays(-20).AddHours(10));
        await WithPaymentAsync("charged", "STREAMCO", -9.99m, Now.Date.AddDays(-5).AddHours(10));
        await WithPaymentAsync("shop", "CORNER SHOP", -4m, Now.Date.AddDays(-3).AddHours(10));

        // Act
        List<UnusualPayment> found = await GetAsync(Today.AddDays(-30), Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(found.Select(static x => x.Kind)).IsEquivalentTo(
            [
                UnusualPaymentKind.EndedBillCharged, UnusualPaymentKind.PossibleDuplicate,
                UnusualPaymentKind.BankCharge
            ], CollectionOrdering.Matching);

            await Assert.That(found[0].BillName).IsEqualTo("Streaming");
            await Assert.That(found[1].Amount).IsEqualTo(3.5m);
            await Assert.That(found[1].AlsoPaidOn).IsEqualTo(DateOnly.FromDateTime(paid));
        }
    }

    [Test]
    public async Task GetUnusual_OutsideTheDays_FindsNothing()
    {
        // Arrange
        DateTime old = Now.Date.AddDays(-40).AddHours(10);
        await WithPaymentAsync("first", "CORNER CAFE", -3.5m, old);
        await WithPaymentAsync("second", "CORNER CAFE", -3.5m, old.AddMinutes(5));
        await WithPaymentAsync("fee", "MONTHLY ACCOUNT FEE", -5m, old);

        // Act
        List<UnusualPayment> found = await GetAsync(Today.AddDays(-30), Today);

        // Assert
        await Assert.That(found).IsEmpty();
    }

    [Test]
    public async Task GetUnusual_TheFirstOfAPairJustBefore_StillFindsTheSecond()
    {
        // Arrange, the first the day before the days asked for
        DateTime second = Now.Date.AddDays(-10).AddHours(1);
        await WithPaymentAsync("first", "CORNER CAFE", -3.5m, second.AddDays(-1));
        await WithPaymentAsync("second", "CORNER CAFE", -3.5m, second);

        // Act
        List<UnusualPayment> found = await GetAsync(DateOnly.FromDateTime(second), Today);

        // Assert
        await Assert.That(found.Single().Kind).IsEqualTo(UnusualPaymentKind.PossibleDuplicate);
    }

    private Task<TestingScenario> WithPaymentAsync(string name, string description, decimal amount,
        DateTime occurredAt)
    {
        TransactionDetails details = new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Type = TransactionType.Debit,
            Category = "PURCHASE",
            ProviderClassifications = [],
            Amount = amount,
            OccurredAt = occurredAt,
            IsPending = false,
            LabelledAsTransfer = false
        };

        return Scenario.Do(s => s.TransactionScenario.WithTransaction(name, Account, details));
    }

    private Task<List<UnusualPayment>> GetAsync(DateOnly from, DateOnly to) =>
        new UnusualActivityReader(CurrentUserFor(Username), DbContextFactory,
                NullLogger<UnusualActivityReader>.Instance, new AccountScope(CurrentUserFor(Username)),
                new FixedTimeProvider(Now, TimeZoneInfo.Utc))
            .GetUnusualAsync(from, to, CancellationToken);
}
