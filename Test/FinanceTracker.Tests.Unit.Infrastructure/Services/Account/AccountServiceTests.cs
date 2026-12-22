using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.Account;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Account;

public class AccountServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_ReturnsLatestTransactionsFirst()
    {
        // Arrange
        DateTime now = DateTime.UtcNow;

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("oldest", "main",
                new TransactionDetailsFaker().Generate() with { Description = "Oldest", OccurredAt = now.AddDays(-3) }))
            .Do(s => s.TransactionScenario.WithTransaction("latest", "main",
                new TransactionDetailsFaker().Generate() with { Description = "Latest", OccurredAt = now.AddDays(-1) }))
            .Do(s => s.TransactionScenario.WithTransaction("middle", "main",
                new TransactionDetailsFaker().Generate() with
                {
                    Description = "Middle", OccurredAt = now.AddDays(-2)
                }));

        AccountService subject = BuildSubject(Username);

        // Act
        List<AccountAndTransactions> accounts = await subject
            .GetAccountsAndMostRecentTransactionsAsync(2, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(string.Join(",", accounts.Single().Transactions!.Select(x => x.Description)))
            .IsEqualTo("Latest,Middle");
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_OlderThanTheFirstLook_StillFound()
    {
        // Arrange, the everyday account has enough this month, the savings account's are a year and years back
        DateTime now = DateTime.UtcNow;

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("everyday", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("savings", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("today", "everyday",
                new TransactionDetailsFaker().Generate() with { Description = "Today", OccurredAt = now }))
            .Do(s => s.TransactionScenario.WithTransaction("yesterday", "everyday",
                new TransactionDetailsFaker().Generate() with { Description = "Yesterday",
                    OccurredAt = now.AddDays(-1) }))
            .Do(s => s.TransactionScenario.WithTransaction("last year", "savings",
                new TransactionDetailsFaker().Generate() with { Description = "Last year",
                    OccurredAt = now.AddDays(-300) }))
            .Do(s => s.TransactionScenario.WithTransaction("years ago", "savings",
                new TransactionDetailsFaker().Generate() with { Description = "Years ago",
                    OccurredAt = now.AddDays(-1000) }));

        AccountService subject = BuildSubject(Username);

        // Act
        List<AccountAndTransactions> accounts = await subject
            .GetAccountsAndMostRecentTransactionsAsync(2, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        Guid savingsId = Scenario.AccountMappings["savings"];

        await Assert.That(string.Join(",",
                accounts.Single(x => x.AccountId == savingsId).Transactions!.Select(x => x.Description)))
            .IsEqualTo("Last year,Years ago");
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_NoneWanted_ReadsNone()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("one", "main"));

        AccountService subject = BuildSubject(Username);

        // Act
        List<AccountAndTransactions> accounts = await subject
            .GetAccountsAndMostRecentTransactionsAsync(0, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Single().Transactions!.Count).IsEqualTo(0);
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_AtTheSameTime_OrderedByIdNewestFirst()
    {
        // Arrange, Postgres returns rows in no set order, so a tie mustn't shuffle between loads
        DateTime now = DateTime.UtcNow.AddDays(-1);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("first", "main",
                new TransactionDetailsFaker().Generate() with { Description = "first", OccurredAt = now }))
            .Do(s => s.TransactionScenario.WithTransaction("second", "main",
                new TransactionDetailsFaker().Generate() with { Description = "second", OccurredAt = now }))
            .Do(s => s.TransactionScenario.WithTransaction("third", "main",
                new TransactionDetailsFaker().Generate() with { Description = "third", OccurredAt = now }));

        // The summary carries no id, so its descriptions, which are the scenario names, stand in
        List<string> expected = Scenario.TransactionMappings
            .OrderByDescending(static x => x.Value)
            .Select(static x => x.Key)
            .ToList();

        AccountService subject = BuildSubject(Username);

        // Act
        List<AccountAndTransactions> accounts = await subject
            .GetAccountsAndMostRecentTransactionsAsync(3, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Single().Transactions!.Select(x => x.Description)).IsEquivalentTo(expected,
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_MapsAccountBalanceBankAndLogo()
    {
        // Arrange
        byte[] logo = [9, 8, 7];

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, userId =>
                new BankConnection(userId, "ob-bank", "Bank", "code", ["accounts"], logo, DateTime.UtcNow,
                    DateTime.UtcNow.AddDays(90))))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-1", "TRANSACTION", "Main Account", "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance("main", new AccountBalance(90m, 100m, DateTime.UtcNow)));

        AccountService subject = BuildSubject(Username);

        // Act
        AccountAndTransactions account = (await subject
            .GetAccountsAndMostRecentTransactionsAsync(5, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(account.AccountName).IsEqualTo("Main Account");
            await Assert.That(account.AccountType).IsEqualTo("TRANSACTION");
            await Assert.That(account.AccountBalance).IsEqualTo(100m);
            await Assert.That(account.AvailableBalance).IsEqualTo(90m);
            await Assert.That(account.ProviderName).IsEqualTo("Bank");
            await Assert.That(account.Logo).IsEquivalentTo(logo);
            await Assert.That(account.Transactions!.Count).IsEqualTo(0);
        }
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_Card_MapsItsEndingAndCreditLimit()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", (userId, connectionId) =>
            {
                BankAccount card = new(userId, connectionId, "card-1", "CREDIT_CARD", "Credit Card", "GBP",
                    BankAccountKind.Card);
                card.UpdateCard(new CardDetails("MASTERCARD", "CREDIT", "1000", null, null));
                return card;
            }))
            .Do(s => s.BankAccountScenario.WithBalance("card", new AccountBalance(81m, -39m, DateTime.UtcNow, 120m)));

        AccountService subject = BuildSubject(Username);

        // Act
        AccountAndTransactions card = (await subject
            .GetAccountsAndMostRecentTransactionsAsync(5, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(card.CardEnding).IsEqualTo("1000");
            await Assert.That(card.CreditLimit).IsEqualTo(120m);
            await Assert.That(card.AccountBalance).IsEqualTo(-39m);
        }
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_WhenAccountHasNoBalance_ReturnsZeroBalances()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

        AccountService subject = BuildSubject(Username);

        // Act
        AccountAndTransactions account = (await subject
            .GetAccountsAndMostRecentTransactionsAsync(5, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(account.AccountBalance).IsEqualTo(0m);
            await Assert.That(account.AvailableBalance).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_MapsPendingStatus()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("pending", "main",
                new TransactionDetailsFaker().Generate() with { IsPending = true, Description = "Pending" }))
            .Do(s => s.TransactionScenario.WithTransaction("booked", "main",
                new TransactionDetailsFaker().Generate() with { IsPending = false, Description = "Booked" }));

        AccountService subject = BuildSubject(Username);

        // Act
        AccountAndTransactions account = (await subject
            .GetAccountsAndMostRecentTransactionsAsync(5, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(account.Transactions!.Single(x => x.Description == "Pending").Status)
                .IsEqualTo("Pending");

            await Assert.That(account.Transactions!.Single(x => x.Description == "Booked").Status)
                .IsEqualTo("Complete");
        }
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_PendingMoneyOut_TakenOffTheBalanceAfterPending()
    {
        // Arrange, £500 with £40 and £10 pending out and £200 pending in, which isn't counted until it settles
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithBalance("main", new AccountBalance(1500m, 500m, DateTime.UtcNow)))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                new TransactionDetailsFaker().Generate() with { IsPending = true, Amount = -40m }))
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "main",
                new TransactionDetailsFaker().Generate() with { IsPending = true, Amount = -10m }))
            .Do(s => s.TransactionScenario.WithTransaction("refund", "main",
                new TransactionDetailsFaker().Generate() with { IsPending = true, Amount = 200m }))
            .Do(s => s.TransactionScenario.WithTransaction("settled", "main",
                new TransactionDetailsFaker().Generate() with { IsPending = false, Amount = -75m }));

        AccountService subject = BuildSubject(Username);

        // Act
        AccountAndTransactions account = (await subject
            .GetAccountsAndMostRecentTransactionsAsync(0, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(account.PendingOut).IsEqualTo(50m);
            await Assert.That(account.BalanceAfterPending).IsEqualTo(450m);
            await Assert.That(account.AvailableBalance).IsEqualTo(1500m);
        }
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_NothingPending_BalanceAfterPendingIsTheBalance()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithBalance("main", new AccountBalance(90m, 100m, DateTime.UtcNow)));

        AccountService subject = BuildSubject(Username);

        // Act
        AccountAndTransactions account = (await subject
            .GetAccountsAndMostRecentTransactionsAsync(0, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(account.PendingOut).IsEqualTo(0m);
            await Assert.That(account.BalanceAfterPending).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_GroupsTransactionsByAccount()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("savings", "bank"))
            .Do(s => s.TransactionScenario.WithTransactions("current", 3))
            .Do(s => s.TransactionScenario.WithTransactions("savings", 1));

        AccountService subject = BuildSubject(Username);

        // Act
        List<AccountAndTransactions> accounts = await subject
            .GetAccountsAndMostRecentTransactionsAsync(10, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Select(x => x.Transactions!.Count)).IsEquivalentTo([3, 1]);
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_OnlyReturnsCurrentUsersAccounts()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("other", "other-bank"))
            .Do(s => s.TransactionScenario.WithTransactions("other", 2));

        AccountService subject = BuildSubject(Username);

        // Act
        List<AccountAndTransactions> accounts = await subject
            .GetAccountsAndMostRecentTransactionsAsync(5, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Count).IsEqualTo(0);
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_WhenUserHasNoAccounts_ReturnsEmpty()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));

        AccountService subject = BuildSubject(Username);

        // Act
        List<AccountAndTransactions> accounts = await subject
            .GetAccountsAndMostRecentTransactionsAsync(1, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ChangeSavingsAsync_OwnAccount_CountsAsSavings()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("pot", "bank",
                static (userId, connectionId) => new BankAccount(userId, connectionId, "pot-1", "TRANSACTION", "Pot",
                    "GBP")));

        AccountService subject = BuildSubject(Username);

        // Act
        await subject.ChangeSavingsAsync(Scenario.AccountMappings["pot"], new ChangeAccountSavings { IsSavings = true },
            CancellationToken);

        // Assert
        AccountAndTransactions pot = (await subject.GetAccountsAndMostRecentTransactionsAsync(0, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        using (Assert.Multiple())
        {
            await Assert.That(pot.IsSavings).IsTrue();
            await Assert.That(pot.CanChangeSavings).IsTrue();
        }
    }

    [Test]
    public async Task ChangeSavingsAsync_SomeoneElsesAccount_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("theirs", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("their-account", "theirs"));

        // Act and assert
        await Assert.ThrowsAsync<NotFoundException>(() => BuildSubject(Username).ChangeSavingsAsync(
            Scenario.AccountMappings["their-account"], new ChangeAccountSavings { IsSavings = true },
            CancellationToken));
    }

    [Test]
    public async Task GetAccountsAndMostRecentTransactionsAsync_Card_CantBeMadeSavings()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank",
                static (userId, connectionId) => new BankAccount(userId, connectionId, "card-1", "CREDIT_CARD", "Card",
                    "GBP")));

        // Act
        AccountAndTransactions card = (await BuildSubject(Username)
            .GetAccountsAndMostRecentTransactionsAsync(0, CancellationToken).ToListAsync(CancellationToken)).Single();

        // Assert
        await Assert.That(card.CanChangeSavings).IsFalse();
    }

    [Test]
    public async Task ChangeIsaAsync_OwnAccount_IsAnIsa()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("isa", "bank",
                static (userId, connectionId) => new BankAccount(userId, connectionId, "isa-1", "SAVINGS", "Cash ISA",
                    "GBP")));

        AccountService subject = BuildSubject(Username);

        // Act
        await subject.ChangeIsaAsync(Scenario.AccountMappings["isa"], new ChangeAccountIsa { IsIsa = true },
            CancellationToken);

        // Assert
        AccountAndTransactions isa = (await subject.GetAccountsAndMostRecentTransactionsAsync(0, CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        await Assert.That(isa.IsIsa).IsTrue();
    }

    [Test]
    public async Task ChangeIsaAsync_Card_IsRefused()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank",
                static (userId, connectionId) => new BankAccount(userId, connectionId, "card-1", "CREDIT_CARD", "Card",
                    "GBP", BankAccountKind.Card)));

        // Act and assert
        await Assert.ThrowsAsync<DomainRuleException>(() => BuildSubject(Username).ChangeIsaAsync(
            Scenario.AccountMappings["card"], new ChangeAccountIsa { IsIsa = true }, CancellationToken));
    }

    private AccountService BuildSubject(string username) => new(CurrentUserFor(username), DbContextFactory,
        NullLogger<AccountService>.Instance, new AccountScope(CurrentUserFor(username)));
}
