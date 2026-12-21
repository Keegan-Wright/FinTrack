using System.Text.Json;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class AccountToolsTests : AiToolTestBase
{
    private readonly IOpenBankingService _openBankingService = Substitute.For<IOpenBankingService>();

    public AccountToolsTests()
    {
        Services.AddSingleton(_openBankingService);
    }

    [Test]
    public async Task ListAccounts_GivesEachWithItsBankAndBalance()
    {
        // Arrange
        AccountInfo card = Account("Card", "Example Bank") with
        {
            Type = "CREDIT_CARD",
            IsCard = true,
            Balance = -39m,
            Available = 81m,
            BalanceAsOf = Now,
            CreditLimit = 120m,
            CardEnding = "1000"
        };

        HasAccounts(card);

        // Act
        JsonElement list = await CallAsync("list_accounts");

        // Assert
        JsonElement account = list.GetProperty("accounts")[0];

        using (Assert.Multiple())
        {
            await Assert.That(account.GetProperty("id").GetGuid()).IsEqualTo(card.Id);
            await Assert.That(account.GetProperty("bank").GetString()).IsEqualTo("Example Bank");
            await Assert.That(account.GetProperty("balance").GetDecimal()).IsEqualTo(-39m);
            await Assert.That(account.GetProperty("balanceOn").GetString()).IsEqualTo("2026-06-15");
            await Assert.That(account.GetProperty("cardEnding").GetString()).IsEqualTo("1000");
            await Assert.That(list.GetProperty("link").GetString()).IsEqualTo("/Accounts");
        }
    }

    [Test]
    public async Task ListAccounts_NeverSynced_HasNoBalanceRatherThanZero()
    {
        // Arrange
        HasAccounts(Account("New", "Example Bank"));

        // Act
        JsonElement list = await CallAsync("list_accounts");

        // Assert
        await Assert.That(list.GetProperty("accounts")[0].TryGetProperty("balance", out _)).IsFalse();
    }

    [Test]
    public async Task ListBanks_GivesOwnConnectionsAndOnlyTheNameOfOthers()
    {
        // Arrange
        Guid connection = Guid.NewGuid();

        HasAccounts(Account("Current", "Example Bank", connection),
            Account("Joint", "Other Bank") with { SharedBy = "Jane Doe" });

        _openBankingService.GetConnectionsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new BankConnectionSummary
            {
                ConnectionId = connection,
                Name = "Example Bank",
                Logo = [1, 2, 3],
                ConsentExpiresAt = Now.AddDays(-1),
                ConsentState = ConsentState.Lapsed
            }
        }.ToAsyncEnumerable());

        // Act
        JsonElement banks = (await CallAsync("list_banks")).GetProperty("banks");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(banks[0].GetProperty("connection").GetString()).IsEqualTo("Lapsed");
            await Assert.That(banks[0].GetProperty("connectionEnds").GetString()).IsEqualTo("2026-06-14");
            await Assert.That(banks[0].GetProperty("accounts")[0].GetString()).IsEqualTo("Current");
            await Assert.That(banks[1].GetProperty("name").GetString()).IsEqualTo("Other Bank");
            await Assert.That(banks[1].GetProperty("accounts")[0].GetString()).IsEqualTo("Joint (shared by Jane Doe)");
            await Assert.That(banks[1].TryGetProperty("connection", out _)).IsFalse();
            await Assert.That(banks[1].TryGetProperty("connectionEnds", out _)).IsFalse();
            await Assert.That(banks.GetRawText()).DoesNotContain("logo");
        }
    }

    [Test]
    public async Task GetRegularPayments_ByBank_GivesOnlyItsAccountsPayments()
    {
        // Arrange
        AccountInfo current = Account("Current", "Example Bank");
        AccountInfo other = Account("Current", "Other Bank");
        HasAccounts(current, other);

        AccountReader.GetRegularPaymentsAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        [
            Payment(current, "Landlord"), Payment(other, "Gym")
        ]);

        // Act
        JsonElement list = await CallAsync("get_regular_payments", new { banks = new[] { "Example Bank" } });

        // Assert
        JsonElement payment = list.GetProperty("payments").EnumerateArray().Single();

        using (Assert.Multiple())
        {
            await Assert.That(payment.GetProperty("payee").GetString()).IsEqualTo("Landlord");
            await Assert.That(payment.GetProperty("kind").GetString()).IsEqualTo("StandingOrder");
            await Assert.That(payment.GetProperty("nextOn").GetString()).IsEqualTo("2026-06-20");
            await Assert.That(payment.GetProperty("bank").GetString()).IsEqualTo("Example Bank");
            await Assert.That(list.GetProperty("note").GetString()).Contains("may have changed");
        }
    }

    private static RegularPayment Payment(AccountInfo account, string payee) => new()
    {
        AccountId = account.Id,
        Kind = RegularPaymentKind.StandingOrder,
        Payee = payee,
        Status = "Active",
        Frequency = "Monthly",
        NextOn = Now.AddDays(5),
        NextAmount = 500m,
        AsOf = Now
    };
}
