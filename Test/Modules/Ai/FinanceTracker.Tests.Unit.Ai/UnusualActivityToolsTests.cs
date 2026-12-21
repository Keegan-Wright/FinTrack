using System.Text.Json;
using FinanceTracker.Infrastructure.Common.Accounts;
using FinanceTracker.Infrastructure.Common.UnusualActivity;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class UnusualActivityToolsTests : AiToolTestBase
{
    private static readonly AccountInfo Current = Account("Current", "Example Bank");
    private static readonly AccountInfo Savings = Account("Savings", "Other Bank");

    private readonly IUnusualActivityReader _reader = Substitute.For<IUnusualActivityReader>();

    public UnusualActivityToolsTests()
    {
        Services.AddSingleton(_reader);
        HasAccounts(Current, Savings);

        _reader.GetUnusualAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new UnusualPayment
                {
                    Kind = UnusualPaymentKind.PossibleDuplicate, AccountId = Current.Id, Description = "CORNER CAFE",
                    Amount = 3.5m, PaidOn = new DateOnly(2026, 6, 10), AlsoPaidOn = new DateOnly(2026, 6, 9)
                },
                new UnusualPayment
                {
                    Kind = UnusualPaymentKind.BankCharge, AccountId = Savings.Id, Description = "MONTHLY ACCOUNT FEE",
                    Amount = 5m, PaidOn = new DateOnly(2026, 6, 1)
                }
            ]);
    }

    [Test]
    public async Task GetUnusualActivity_LastNinetyDaysByDefault_NamesTheAccountAndLinksTheDays()
    {
        // Act
        JsonElement unusual = await CallAsync("get_unusual_activity");

        // Assert
        JsonElement duplicate = unusual.GetProperty("payments")[0];

        using (Assert.Multiple())
        {
            await _reader.Received(1).GetUnusualAsync(new DateOnly(2026, 3, 18), new DateOnly(2026, 6, 15),
                Arg.Any<CancellationToken>());

            await Assert.That(duplicate.GetProperty("kind").GetString()).IsEqualTo("PossibleDuplicate");
            await Assert.That(duplicate.GetProperty("account").GetString()).StartsWith("Current");

            await Assert.That(duplicate.GetProperty("link").GetString())
                .StartsWith("/Transactions#from=2026-06-09&to=2026-06-10");
        }
    }

    [Test]
    public async Task GetUnusualActivity_NarrowedToAnAccount_LeavesTheOthersOut()
    {
        // Act
        JsonElement unusual = await CallAsync("get_unusual_activity", new { accountIds = new[] { Savings.Id } });

        // Assert
        await Assert.That(unusual.GetProperty("payments").EnumerateArray()
                .Select(static x => x.GetProperty("payment").GetString()!))
            .IsEquivalentTo(["MONTHLY ACCOUNT FEE"]);
    }

    [Test]
    public async Task GetUnusualActivity_MoreThanAYear_IsRefused()
    {
        // Act
        JsonElement refusal = await CallAsync("get_unusual_activity", new { from = "2025-01-01", to = "2026-06-01" });

        // Assert
        await _reader.DidNotReceiveWithAnyArgs().GetUnusualAsync(default, default, CancellationToken.None);
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("more than 366 days");
    }
}
