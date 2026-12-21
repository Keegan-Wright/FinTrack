using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.Account;
using FinanceTracker.Infrastructure.Common.Accounts;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Account;

public class AccountReaderTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task GetAccountsAsync_MapsACardWithItsBankAndBalance()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, Bank("Example Bank")))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", (userId, connectionId) =>
            {
                BankAccount card = new(userId, connectionId, "card-1", "CREDIT_CARD", "Credit Card", "GBP",
                    BankAccountKind.Card);
                card.UpdateCard(new CardDetails("MASTERCARD", "CREDIT", "1000", null, null));
                return card;
            }))
            .Do(s => s.BankAccountScenario.WithBalance("card", new AccountBalance(81m, -39m, Now, 120m)));

        // Act
        AccountInfo card = (await BuildSubject().GetAccountsAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(card.Id).IsEqualTo(Scenario.AccountMappings["card"]);
            await Assert.That(card.ConnectionId).IsEqualTo(Scenario.ConnectionMappings["bank"]);
            await Assert.That(card.Name).IsEqualTo("Credit Card");
            await Assert.That(card.Bank).IsEqualTo("Example Bank");
            await Assert.That(card.IsCard).IsTrue();
            await Assert.That(card.Balance).IsEqualTo(-39m);
            await Assert.That(card.Available).IsEqualTo(81m);
            await Assert.That(card.BalanceAsOf).IsEqualTo(Now);
            await Assert.That(card.CreditLimit).IsEqualTo(120m);
            await Assert.That(card.CardEnding).IsEqualTo("1000");
            await Assert.That(card.SharedBy).IsNull();
        }
    }

    [Test]
    public async Task GetAccountsAsync_NeverSynced_HasNoBalance()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

        // Act
        AccountInfo account = (await BuildSubject().GetAccountsAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(account.Balance).IsNull();
            await Assert.That(account.Available).IsNull();
            await Assert.That(account.BalanceAsOf).IsNull();
        }
    }

    [Test]
    public async Task GetAccountsAsync_OrdersByBankThenName()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("other", Username, Bank("Other Bank")))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, Bank("Example Bank")))
            .Do(s => s.BankAccountScenario.WithAccount("a", "other", Named("Current")))
            .Do(s => s.BankAccountScenario.WithAccount("b", "bank", Named("Savings")))
            .Do(s => s.BankAccountScenario.WithAccount("c", "bank", Named("Current")));

        // Act
        List<AccountInfo> accounts = await BuildSubject().GetAccountsAsync(CancellationToken);

        // Assert
        await Assert.That(string.Join(",", accounts.Select(static x => $"{x.Bank} {x.Name}")))
            .IsEqualTo("Example Bank Current,Example Bank Savings,Other Bank Current");
    }

    [Test]
    public async Task AnotherUsersAccounts_AreNeverRead()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("other", "other-bank"))
            .Do(s => s.BankAccountScenario.WithStandingOrders("other", new StandingOrderDetailsFaker().Generate()));

        // Act
        List<AccountInfo> accounts = await BuildSubject().GetAccountsAsync(CancellationToken);
        List<RegularPayment> payments = await BuildSubject().GetRegularPaymentsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts).IsEmpty();
            await Assert.That(payments).IsEmpty();
        }
    }

    [Test]
    public async Task GetRegularPaymentsAsync_MapsStandingOrdersAndDirectDebits()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithStandingOrders("main", new StandingOrderDetailsFaker().Generate() with
            {
                Reference = "PRIVATE-REF",
                Payee = "Landlord",
                Frequency = "IntrvlMnthDay:01:15",
                NextPaymentDate = Now,
                NextPaymentAmount = 500m,
                FinalPaymentDate = default
            }))
            .Do(s => s.BankAccountScenario.WithDirectDebits("main", new DirectDebitDetailsFaker().Generate() with
            {
                Name = "Energy", PreviousPaymentDate = Now, PreviousPaymentAmount = 90m
            }));

        // Act
        List<RegularPayment> payments = await BuildSubject().GetRegularPaymentsAsync(CancellationToken);

        // Assert, by payee
        using (Assert.Multiple())
        {
            await Assert.That(payments.Count).IsEqualTo(2);
            await Assert.That(payments[0].Kind).IsEqualTo(RegularPaymentKind.DirectDebit);
            await Assert.That(payments[0].Payee).IsEqualTo("Energy");
            await Assert.That(payments[0].LastPaid).IsEqualTo(90m);
            await Assert.That(payments[0].NextOn).IsNull();
            await Assert.That(payments[1].Kind).IsEqualTo(RegularPaymentKind.StandingOrder);
            await Assert.That(payments[1].Payee).IsEqualTo("Landlord");
            await Assert.That(payments[1].Frequency).IsEqualTo("Monthly");
            await Assert.That(payments[1].NextOn).IsEqualTo(Now);
            await Assert.That(payments[1].NextAmount).IsEqualTo(500m);
            await Assert.That(payments[1].EndsOn).IsNull();

            await Assert.That(payments.Select(static x => x.ToString())).All()
                .Satisfy(x => x.DoesNotContain("PRIVATE-REF"));
        }
    }

    [Test]
    public async Task GetRegularPaymentsAsync_DatesTheBankLeftOut_AreNull()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithStandingOrders("main", new StandingOrderDetailsFaker().Generate() with
            {
                NextPaymentDate = default, NextPaymentAmount = 0m
            }));

        // Act
        RegularPayment payment = (await BuildSubject().GetRegularPaymentsAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(payment.NextOn).IsNull();
            await Assert.That(payment.NextAmount).IsNull();
        }
    }

    private AccountReader BuildSubject() => new(CurrentUserFor(Username), DbContextFactory,
        NullLogger<AccountReader>.Instance, new AccountScope(CurrentUserFor(Username)));

    private static Func<Guid, BankConnection> Bank(string name) => userId => new BankConnection(userId, $"ob-{name}",
        name, "code", ["accounts"], [1], Now, Now.AddDays(90));

    private static Func<Guid, Guid, BankAccount> Named(string name) => (userId, connectionId) =>
        new BankAccount(userId, connectionId, $"ext-{Guid.NewGuid():N}", "TRANSACTION", name, "GBP");
}
