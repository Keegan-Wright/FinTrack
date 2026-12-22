using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Account;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.TaxYears;
using FinanceTracker.Infrastructure.Transactions;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.TaxYears;

/// <summary>
/// A user with a cash ISA and a saver, in the 2026 to 2027 tax year. £5,000 paid into the ISA, £30 interest on it,
/// and £12.34 interest on the saver. £4,000 was paid into the ISA the tax year before.
/// </summary>
public class TaxYearServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("isa", "bank",
                static (userId, connectionId) => Account(userId, connectionId, "isa-1", "Cash ISA")))
            .Do(s => s.BankAccountScenario.WithAccount("saver", "bank",
                static (userId, connectionId) => Account(userId, connectionId, "saver-1", "Saver")))
            .Do(s => s.TransactionScenario.WithTransactions("isa",
            [
                Details("CREDIT", 5_000m, new DateTime(2026, 4, 10, 12, 0, 0, DateTimeKind.Utc)),
                Details("INTEREST", 30m, new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc)),
                Details("CREDIT", 4_000m, new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc))
            ]))
            .Do(s => s.TransactionScenario.WithTransactions("saver",
            [
                Details("INTEREST", 12.34m, new DateTime(2026, 8, 1, 12, 0, 0, DateTimeKind.Utc))
            ]))
            .Do(s => s.TransactionScenario.WithTransaction("bonus", "saver",
                Details("CREDIT", 7.66m, new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc))));

        await Accounts(Username).ChangeIsaAsync(Scenario.AccountMappings["isa"], new ChangeAccountIsa { IsIsa = true },
            CancellationToken);
    }

    [Test]
    public async Task GetTaxYearAsync_ThisYear_AddsUpTheIsaAndTheInterestOutsideIt()
    {
        // Act
        TaxYearSummary year = await TaxYears(Username).GetTaxYearAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.StartYear).IsEqualTo(2026);
            await Assert.That(year.Start).IsEqualTo(new DateOnly(2026, 4, 6));
            await Assert.That(year.End).IsEqualTo(new DateOnly(2027, 4, 5));
            await Assert.That(year.IsCurrent).IsTrue();
            await Assert.That(year.IsaAllowance).IsEqualTo(20_000m);
            await Assert.That(year.IsaPaidIn).IsEqualTo(5_000m);
            await Assert.That(year.IsaAccounts.Single().Name).IsEqualTo("Cash ISA");
            await Assert.That(year.SavingsAllowance).IsEqualTo(1_000m);
            await Assert.That(year.InterestEarned).IsEqualTo(12.34m);
            await Assert.That(year.InterestAccounts.Single().Name).IsEqualTo("Saver");
        }
    }

    [Test]
    public async Task GetTaxYearAsync_TheYearBefore_HasItsOwnPayments()
    {
        // Act
        TaxYearSummary year = await TaxYears(Username).GetTaxYearAsync(2025, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.IsCurrent).IsFalse();
            await Assert.That(year.IsaPaidIn).IsEqualTo(4_000m);
            await Assert.That(year.InterestEarned).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetTaxYearAsync_AYearNotStarted_Throws() =>
        await Assert.That(() => TaxYears(Username).GetTaxYearAsync(2027, CancellationToken))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task GetTaxYearAsync_SomeoneElse_SeesNoneOfIt()
    {
        // Act
        TaxYearSummary year = await TaxYears(OtherUsername).GetTaxYearAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.IsaPaidIn).IsEqualTo(0m);
            await Assert.That(year.IsaAccounts).IsEmpty();
            await Assert.That(year.InterestEarned).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task ChangeInterestAsync_InterestTheBankMissed_Counts()
    {
        // Act
        Transaction bonus = await Transactions(Username).ChangeInterestAsync(Scenario.TransactionMappings["bonus"],
            new ChangeTransactionInterest { IsInterest = true }, CancellationToken);

        TaxYearSummary year = await TaxYears(Username).GetTaxYearAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bonus.IsInterest).IsTrue();
            await Assert.That(year.InterestEarned).IsEqualTo(20m);
        }
    }

    [Test]
    public async Task ChangeIsaAsync_NoLongerAnIsa_LeavesItsPaymentsOut_AndCountsItsInterest()
    {
        // Act
        await Accounts(Username).ChangeIsaAsync(Scenario.AccountMappings["isa"],
            new ChangeAccountIsa { IsIsa = false }, CancellationToken);

        TaxYearSummary year = await TaxYears(Username).GetTaxYearAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.IsaPaidIn).IsEqualTo(0m);
            await Assert.That(year.IsaAccounts).IsEmpty();
            await Assert.That(year.InterestEarned).IsEqualTo(42.34m);
        }
    }

    [Test]
    public async Task ChangeAllowancesAsync_Saved_AreMeasuredAgainstFromThen()
    {
        // Act
        TaxYearSummary changed = await TaxYears(Username).ChangeAllowancesAsync(
            new ChangeTaxYearAllowances { IsaAllowance = 25_000m, SavingsAllowance = 500m }, null, CancellationToken);

        TaxYearSummary again = await TaxYears(Username).GetTaxYearAsync(2025, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.IsaAllowance).IsEqualTo(25_000m);
            await Assert.That(changed.SavingsAllowance).IsEqualTo(500m);
            await Assert.That(again.IsaAllowance).IsEqualTo(25_000m);
            await Assert.That(again.SavingsAllowance).IsEqualTo(500m);
        }
    }

    [Test]
    public async Task ChangeAllowancesAsync_Twice_KeepsOneSettings()
    {
        // Act
        await TaxYears(Username).ChangeAllowancesAsync(
            new ChangeTaxYearAllowances { IsaAllowance = 25_000m, SavingsAllowance = 500m }, null, CancellationToken);

        TaxYearSummary changed = await TaxYears(Username).ChangeAllowancesAsync(
            new ChangeTaxYearAllowances { IsaAllowance = 20_000m, SavingsAllowance = 0m }, null, CancellationToken);

        // Assert
        await Assert.That(changed.SavingsAllowance).IsEqualTo(0m);
    }

    private static BankAccount Account(Guid userId, Guid connectionId, string externalId, string name) =>
        new(userId, connectionId, externalId, "SAVINGS", name, "GBP");

    private static TransactionDetails Details(string category, decimal amount, DateTime occurredAt) =>
        new(Guid.NewGuid().ToString(), "PAYMENT", TransactionType.Credit, category, amount, "GBP", occurredAt, false,
            [], TransactionMetadata.None, false);

    private TaxYearService TaxYears(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<TaxYearService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));

    private AccountService Accounts(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<AccountService>.Instance,
            new AccountScope(CurrentUserFor(username)));

    private TransactionsService Transactions(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<TransactionsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));
}
