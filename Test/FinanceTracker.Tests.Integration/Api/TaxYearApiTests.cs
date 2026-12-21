using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

public class TaxYearApiTests : IntegrationTestBase
{
    [Test]
    public async Task GetTaxYear_IsaMarkedAndInterestMarked_CountsThem()
    {
        // Arrange, 3,000 into an ISA, 12 of interest the bank calls interest and 5 the user says is
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("isa", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "isa-1", "SAVINGS", "Cash ISA", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "main-1", "TRANSACTION", "Main", "GBP")))
            .Do(s => s.TransactionScenario.WithTransaction("deposit", "isa", MoneyIn("DEPOSIT", "TRANSFER", 3_000m)))
            .Do(s => s.TransactionScenario.WithTransaction("interest", "main",
                MoneyIn("GROSS INTEREST", "INTEREST", 12m)))
            .Do(s => s.TransactionScenario.WithTransaction("bonus", "main", MoneyIn("BONUS RATE", "CREDIT", 5m)));

        ApiSession api = ApiFor(user);

        await api.Get<IAccountService>().ChangeIsaAsync(Scenario.AccountMappings["isa"],
            new ChangeAccountIsa { IsIsa = true }, CancellationToken);

        Transaction bonus = await api.Get<ITransactionsService>().ChangeInterestAsync(
            Scenario.TransactionMappings["bonus"], new ChangeTransactionInterest { IsInterest = true },
            CancellationToken);

        // Act
        TaxYearSummary year = await api.Get<ITaxYearService>().GetTaxYearAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bonus.IsInterest).IsTrue();
            await Assert.That(year.IsCurrent).IsTrue();
            await Assert.That(year.IsaPaidIn).IsEqualTo(3_000m);
            await Assert.That(year.IsaAccounts.Single().Name).IsEqualTo("Cash ISA");
            await Assert.That(year.InterestEarned).IsEqualTo(17m);
            await Assert.That(year.IsaAllowance).IsEqualTo(20_000m);
            await Assert.That(year.SavingsAllowance).IsEqualTo(1_000m);
        }
    }

    [Test]
    public async Task ChangeAllowances_SavesThem_AndAYearNotStartedIsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ITaxYearService service = ApiFor(user).Get<ITaxYearService>();

        // Act
        TaxYearSummary changed = await service.ChangeAllowancesAsync(
            new ChangeTaxYearAllowances { IsaAllowance = 20_000m, SavingsAllowance = 500m }, null,
            CancellationToken);

        int future = changed.StartYear + 1;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.SavingsAllowance).IsEqualTo(500m);

            await Assert.That((await service.GetTaxYearAsync(null, CancellationToken)).SavingsAllowance)
                .IsEqualTo(500m);

            await Assert.That(() => service.GetTaxYearAsync(future, CancellationToken))
                .Throws<ArgumentOutOfRangeException>();
        }
    }

    [Test]
    public async Task ChangeAllowances_BelowZero_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ITaxYearService service = ApiFor(user).Get<ITaxYearService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.ChangeAllowancesAsync(new ChangeTaxYearAllowances { IsaAllowance = -1m, SavingsAllowance = 0m },
                null, CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ChangeIsaPaidElsewhere_TheirIsaAsset_CountsIt_AndSomeoneElseCantChangeIt()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        ApiSession api = ApiFor(user);

        Asset shares = await api.Get<IAssetsService>().AddAssetAsync(new NewAsset
        {
            Name = "Stocks ISA", Kind = AssetKind.Investments, Value = 12_000m,
            ValuedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), RemindEveryMonths = null, IsIsa = true
        }, CancellationToken);

        // Act
        TaxYearSummary year = await api.Get<ITaxYearService>().ChangeIsaPaidElsewhereAsync(shares.Id,
            new ChangeIsaPaidElsewhere { Amount = 4_000m }, null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(shares.IsIsa).IsTrue();
            await Assert.That(year.IsaPaidIn).IsEqualTo(4_000m);
            await Assert.That(year.IsaAssets.Single().PaidElsewhere).IsEqualTo(4_000m);

            await Assert.That(() => ApiFor(other).Get<ITaxYearService>().ChangeIsaPaidElsewhereAsync(shares.Id,
                new ChangeIsaPaidElsewhere { Amount = 1m }, null, CancellationToken)).Throws<NotFoundException>();
        }
    }

    private static TransactionDetails MoneyIn(string description, string category, decimal amount) =>
        new(Guid.NewGuid().ToString(), description, TransactionType.Credit, category, amount, "GBP",
            DateTime.UtcNow.AddMinutes(-5), false, [], TransactionMetadata.None, false);
}
