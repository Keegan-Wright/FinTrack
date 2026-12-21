using FinanceTracker.Contracts;
using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.SettleUp;

public class SettleUpServiceTests : SettleUpTestBase
{
    [Test]
    public async Task Get_HalfAPaymentForSomeone_TheyOweIt()
    {
        // Arrange
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", Scenario.HouseholdMemberMappings[Sam]);

        // Act
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(sam.Name).IsEqualTo("Sam Other");
            await Assert.That(sam.Balance).IsEqualTo(20m);
            await Assert.That(sam.IsLinked).IsFalse();
            await Assert.That(sam.Entries.Count).IsEqualTo(1);
            await Assert.That(sam.Entries[0].Kind).IsEqualTo(SettleUpEntryKind.YouShared);
            await Assert.That(sam.Entries[0].Description).IsEqualTo("SUPERMARKET");
            await Assert.That(sam.Entries[0].On).IsEqualTo(PaidOn);
        }
    }

    [Test]
    public async Task Get_MoneyInFromThem_IsOffered()
    {
        // Arrange
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", samId);
        await WithTransactionAsync("in", "SAM OTHER", 15m);
        await WithMemberAsync("in", samId);

        // Act
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        SettlementOffer offer = sam.Offers.Single();

        using (Assert.Multiple())
        {
            await Assert.That(offer.TransactionId).IsEqualTo(Scenario.TransactionMappings["in"]);
            await Assert.That(offer.Amount).IsEqualTo(15m);
            await Assert.That(offer.Direction).IsEqualTo(SettlementDirection.TheyPaid);
        }
    }

    [Test]
    public async Task Settle_WithAnOffer_CountsItAndStopsOfferingIt()
    {
        // Arrange
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", samId);
        await WithTransactionAsync("in", "SAM OTHER", 15m);
        await WithMemberAsync("in", samId);

        // Act
        SettleUpPerson sam = await Subject().SettleAsync(samId, new RecordSettlement
        {
            Direction = SettlementDirection.TheyPaid,
            Amount = 15m,
            TransactionId = Scenario.TransactionMappings["in"]
        }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(sam.Balance).IsEqualTo(5m);
            await Assert.That(sam.Offers).IsEmpty();
            await Assert.That(sam.Entries.Count(static x => x.Kind == SettleUpEntryKind.TheyPaid)).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Settle_ByHand_TakesItOff()
    {
        // Arrange
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", samId);

        // Act
        await Subject().SettleAsync(samId, new RecordSettlement
        {
            Direction = SettlementDirection.TheyPaid,
            Amount = 20m,
            On = PaidOn,
            Note = "  Cash  "
        }, CancellationToken);

        // Assert
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);
        SettleUpEntry settlement = sam.Entries.Single(static x => x.SettlementId is not null);

        using (Assert.Multiple())
        {
            await Assert.That(sam.Balance).IsEqualTo(0m);
            await Assert.That(settlement.Note).IsEqualTo("Cash");
            await Assert.That(settlement.Automatic).IsFalse();
        }
    }

    [Test]
    public async Task Settle_SomeoneElsesMember_IsNotFound()
    {
        Guid samId = Scenario.HouseholdMemberMappings[Sam];

        await Assert.That(() => Subject(OtherUsername).SettleAsync(samId,
                new RecordSettlement { Direction = SettlementDirection.TheyPaid, Amount = 5m }, CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task RemoveSettlement_PutsItBackOnWhatsOwed()
    {
        // Arrange
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", samId);

        SettleUpPerson settled = await Subject().SettleAsync(samId,
            new RecordSettlement { Direction = SettlementDirection.TheyPaid, Amount = 20m }, CancellationToken);

        Guid settlementId = settled.Entries.Single(static x => x.SettlementId is not null).SettlementId!.Value;

        // Act
        await Subject().RemoveSettlementAsync(settlementId, CancellationToken);

        // Assert
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);
        await Assert.That(sam.Balance).IsEqualTo(20m);
    }

    [Test]
    public async Task DismissPayment_StopsOfferingIt()
    {
        // Arrange
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", samId);
        await WithTransactionAsync("in", "SAM OTHER", 15m);
        await WithMemberAsync("in", samId);

        // Act
        await Subject().DismissPaymentAsync(Scenario.TransactionMappings["in"], CancellationToken);

        // Assert
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(sam.Offers).IsEmpty();
            await Assert.That(sam.Balance).IsEqualTo(20m);
        }
    }

    [Test]
    public async Task Get_Linked_BothSeeOneBalance_FromTheirOwnSide()
    {
        // Arrange
        Guid patId = await LinkAsync();
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", Scenario.HouseholdMemberMappings[Sam]);
        await WithTransactionAsync("takeaway", "TAKEAWAY", -30m, OthersEveryday);
        await HalveWithAsync("takeaway", patId);

        // Act
        SettleUpPerson fromPat = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);

        SettleUpPerson fromSam =
            await Subject(OtherUsername).GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        SettleUpEntry theirs = fromPat.Entries.Single(static x => x.FromTheirSide);

        using (Assert.Multiple())
        {
            await Assert.That(fromPat.IsLinked).IsTrue();
            await Assert.That(fromPat.Balance).IsEqualTo(5m);
            await Assert.That(fromSam.Balance).IsEqualTo(-5m);
            await Assert.That(theirs.Kind).IsEqualTo(SettleUpEntryKind.TheyShared);
            await Assert.That(theirs.TransactionId).IsNull();
        }
    }

    [Test]
    public async Task Get_LinkedWithoutAMemberForThem_ShowsTheirSideOnly()
    {
        // Arrange, the second user keeps a balance, the first has no member for them
        Guid patId = await LinkAsync();
        await RemoveSamAsync();
        await WithTransactionAsync("takeaway", "TAKEAWAY", -30m, OthersEveryday);
        await HalveWithAsync("takeaway", patId);

        // Act
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(sam.HouseholdMemberId).IsNull();
            await Assert.That(sam.Name).IsEqualTo("Sam Other");
            await Assert.That(sam.Balance).IsEqualTo(-15m);
            await Assert.That(sam.Offers).IsEmpty();
        }
    }

    [Test]
    public async Task Settle_PayingALinkedUser_IsRefused_AsTheyRecordIt()
    {
        // Arrange
        await LinkAsync();
        Guid samId = Scenario.HouseholdMemberMappings[Sam];

        // Act and assert
        await Assert.That(() => Subject().SettleAsync(samId,
                new RecordSettlement { Direction = SettlementDirection.YouPaid, Amount = 5m }, CancellationToken))
            .Throws<DomainRuleException>();
    }

    private async Task RemoveSamAsync()
    {
        await using FinanceTrackerContext context =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        context.HouseholdMembers.Remove(context.HouseholdMembers.Single(x => x.Id == samId));
        await context.SaveChangesAsync(CancellationToken);
    }
}
