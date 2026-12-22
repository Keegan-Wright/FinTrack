using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Tests.Integration.Http;
using HouseholdMember = FinanceTracker.Contracts.HouseholdMember.HouseholdMember;

namespace FinanceTracker.Tests.Integration.Api;

public class SettleUpApiTests : IntegrationTestBase
{
    [Test]
    public async Task Settle_ByHand_IsListedAndCanBeRemoved()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        HouseholdMember sam = await AddSamAsync(user);
        ISettleUpService service = ApiFor(user).Get<ISettleUpService>();

        // Act
        SettleUpPerson settled = await service.SettleAsync(sam.Id, new RecordSettlement
        {
            Direction = SettlementDirection.YouPaid,
            Amount = 12.5m,
            On = new DateOnly(2026, 12, 1),
            Note = "Cash"
        }, CancellationToken);

        Guid settlementId = settled.Entries.Single().SettlementId!.Value;
        await service.RemoveSettlementAsync(settlementId, CancellationToken);

        SettleUpPerson afterRemoving =
            await service.GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settled.Name).IsEqualTo("Sam Smith");
            await Assert.That(settled.Balance).IsEqualTo(12.5m);
            await Assert.That(settled.Entries.Single().Note).IsEqualTo("Cash");
            await Assert.That(afterRemoving.Balance).IsEqualTo(0m);
            await Assert.That(afterRemoving.Entries).IsEmpty();
        }
    }

    [Test]
    public async Task Settle_NothingPaid_IsRejected()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        HouseholdMember sam = await AddSamAsync(user);

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            ApiFor(user).Get<ISettleUpService>().SettleAsync(sam.Id,
                new RecordSettlement { Direction = SettlementDirection.TheyPaid, Amount = 0m }, CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Settle_AnotherUsersMember_IsNotFound()
    {
        // Arrange
        SignedInUser owner = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        HouseholdMember theirs = await AddSamAsync(owner);

        // Act and assert
        await Assert.That(() => ApiFor(other).Get<ISettleUpService>().SettleAsync(theirs.Id,
                new RecordSettlement { Direction = SettlementDirection.TheyPaid, Amount = 5m }, CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task DismissPayment_NotOffered_IsNotFound()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        // Act and assert
        await Assert.That(() => ApiFor(user).Get<ISettleUpService>()
                .DismissPaymentAsync(Guid.NewGuid(), CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task SharingActivity_WithNoOneSharing_IsEmpty()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        // Act
        List<SharingActivityLine> lines = await ApiFor(user).Get<ISharingService>()
            .GetActivityAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(lines).IsEmpty();
    }

    private Task<HouseholdMember> AddSamAsync(SignedInUser user) =>
        ApiFor(user).Get<IHouseholdMemberService>().AddHouseholdMemberAsync(
            new AddHouseholdMember { FirstName = "Sam", LastName = "Smith", MonthlyIncome = 1m }, CancellationToken);
}
