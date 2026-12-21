using System.Text.Json;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class SettleUpToolsTests : AiToolTestBase
{
    private readonly ISettleUpService _settleUpService = Substitute.For<ISettleUpService>();

    public SettleUpToolsTests()
    {
        Services.AddSingleton(_settleUpService);

        _settleUpService.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new SettleUpPerson
            {
                HouseholdMemberId = Guid.NewGuid(),
                Name = "A partner",
                Balance = -12.5m,
                IsLinked = true,
                Entries =
                [
                    new SettleUpEntry
                    {
                        Kind = SettleUpEntryKind.TheyShared, Amount = 12.5m, On = new DateOnly(2026, 6, 1),
                        Description = "TAKEAWAY", FromTheirSide = true
                    }
                ],
                Offers =
                [
                    new SettlementOffer
                    {
                        TransactionId = Guid.NewGuid(), Amount = 12.5m, On = new DateOnly(2026, 6, 2),
                        Description = "A PARTNER", Direction = SettlementDirection.YouPaid
                    }
                ]
            }
        }.ToAsyncEnumerable());
    }

    [Test]
    public async Task GetSettleUp_GivesEachPersonsBalance_AndWhatHappened()
    {
        // Act
        JsonElement settleUp = await CallAsync("get_settle_up");

        // Assert
        JsonElement partner = settleUp.GetProperty("people")[0];

        using (Assert.Multiple())
        {
            await Assert.That(partner.GetProperty("name").GetString()).IsEqualTo("A partner");
            await Assert.That(partner.GetProperty("theyOweYou").GetDecimal()).IsEqualTo(-12.5m);
            await Assert.That(partner.GetProperty("isLinked").GetBoolean()).IsTrue();
            await Assert.That(partner.GetProperty("paymentsToCheck").GetInt32()).IsEqualTo(1);

            await Assert.That(partner.GetProperty("recent")[0].GetProperty("payment").GetString())
                .IsEqualTo("TAKEAWAY");

            await Assert.That(settleUp.GetProperty("link").GetString()).IsEqualTo("/SettleUp");
        }
    }
}
