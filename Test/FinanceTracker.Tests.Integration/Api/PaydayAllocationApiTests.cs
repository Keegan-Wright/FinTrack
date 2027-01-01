using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

public class PaydayAllocationApiTests : IntegrationTestBase
{
    [Test]
    public async Task SaveAllocation_CanBeReadWorkedOutAndDeleted()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await SeedAccountAsync(user, "main");
        Guid accountId = Scenario.AccountMappings["main"];
        IPaydayAllocationService service = ApiFor(user).Get<IPaydayAllocationService>();

        // Act
        YourPaydayAllocation saved = await service.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = accountId,
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 1_000m,
            Lines =
            [
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Pension top-up",
                    Destination = AllocationDestination.OffFinTrack, Amount = AllocationAmount.Percent, Value = 5m
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

        YourPaydayAllocation read = await service.GetAllocationAsync(CancellationToken);
        PaydayAllocationChoices choices = await service.GetChoicesAsync(CancellationToken);
        bool deleted = await service.DeleteAllocationAsync(CancellationToken);
        bool deletedAgain = await service.DeleteAllocationAsync(CancellationToken);
        YourPaydayAllocation afterDelete = await service.GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(saved.IsSetUp).IsTrue();
            await Assert.That(read.Lines.Select(static x => x.Id)).IsEquivalentTo(saved.Lines.Select(static x => x.Id));
            await Assert.That(read.Lines[0].Name).IsEqualTo("Pension top-up");

            await Assert.That(read.Payday!.Lines.Select(static x => x.Given)).IsEquivalentTo([50m, 950m],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(choices.Accounts.Select(static x => x.Id)).IsEquivalentTo([accountId]);
            await Assert.That(deleted).IsTrue();
            await Assert.That(deletedAgain).IsFalse();
            await Assert.That(afterDelete.IsSetUp).IsFalse();
        }
    }

    [Test]
    public async Task ThisPayday_LinesCanBeTickedAndGivenAnAmount()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await SeedAccountAsync(user, "main");
        IPaydayAllocationService service = ApiFor(user).Get<IPaydayAllocationService>();

        YourPaydayAllocation saved = await service.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"],
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 1_000m,
            Lines =
            [
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Rent", Destination = AllocationDestination.OffFinTrack,
                    Amount = AllocationAmount.Fixed, Value = 650m
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

        Guid rentId = saved.Lines[0].Id;

        // Act
        await service.TickLineAsync(rentId, new TickPaydayLine { IsDone = true }, CancellationToken);

        YourPaydayAllocation changed = await service.ChangeLineAmountAsync(rentId,
            new ChangePaydayLineAmount { Amount = 600m }, CancellationToken);

        // Assert
        AllocatedPaydayLine rent = changed.Payday!.Lines[0];

        using (Assert.Multiple())
        {
            await Assert.That(rent.Progress).IsEqualTo(AllocationLineProgress.ByHand);
            await Assert.That(rent.Given).IsEqualTo(600m);
            await Assert.That(changed.Payday.IsDone).IsTrue();
        }
    }

    [Test]
    public async Task ThisPayday_AmountBelowZero_IsABadRequest_AndNothingSetUp_IsNotFound()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IPaydayAllocationService service = ApiFor(user).Get<IPaydayAllocationService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.ChangeLineAmountAsync(Guid.NewGuid(), new ChangePaydayLineAmount { Amount = -1m },
                CancellationToken));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

            await Assert.That(() => service.TickLineAsync(Guid.NewGuid(), new TickPaydayLine { IsDone = true },
                CancellationToken)).Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task SaveAllocation_SomeoneElsesAccount_IsNotFound()
    {
        // Arrange
        SignedInUser owner = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        await SeedAccountAsync(owner, "theirs");

        // Act, Assert
        await Assert.That(() => ApiFor(other).Get<IPaydayAllocationService>().SaveAllocationAsync(
                new SavePaydayAllocation { AccountId = Scenario.AccountMappings["theirs"] }, CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task SaveAllocation_TwoTakingWhatsLeft_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await SeedAccountAsync(user, "main");
        IPaydayAllocationService service = ApiFor(user).Get<IPaydayAllocationService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.SaveAllocationAsync(new SavePaydayAllocation
            {
                AccountId = Scenario.AccountMappings["main"],
                Lines =
                [
                    new PaydayAllocationLine { Kind = AllocationLineKind.Remainder },
                    new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
                ]
            }, CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task HouseholdPay_MovingTheRestOn_IsKeptAndPaysTheLinesFromThere()
    {
        // Arrange, 3,000 paid in and 400 going on to the saver
        SignedInUser user = await RegisterUserAsync(firstName: "Alex");
        await SeedAccountAsync(user, "shared");
        await SeedAccountAsync(user, "spending");
        await SeedAccountAsync(user, "saver");
        ApiSession api = ApiFor(user);
        IPaydayAllocationService payday = api.Get<IPaydayAllocationService>();
        Guid spending = Scenario.AccountMappings["spending"];

        HouseholdMember self = await api.Get<IHouseholdMemberService>().UpdateOwnIncomeAsync(
            new UpdateOwnIncome { FollowsPay = false, MonthlyIncome = 3_000m }, CancellationToken);

        await payday.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["shared"],
            RestAccountId = spending,
            Basis = AllocationBasis.HouseholdPay,
            Sharing = PotSharing.KeepSome,
            Payers = [new PaydayPayer { MemberId = self.Id }],
            Lines =
            [
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Rainy day",
                    Destination = AllocationDestination.Account,
                    DestinationAccountId = Scenario.AccountMappings["saver"], Amount = AllocationAmount.Fixed,
                    Value = 400m
                }
            ]
        }, CancellationToken);

        // Act
        YourPaydayAllocation read = await payday.GetAllocationAsync(CancellationToken);

        // Assert
        List<PaydayTransfer> transfers = read.Payday!.Transfers;

        using (Assert.Multiple())
        {
            await Assert.That(read.RestAccountId).IsEqualTo(spending);

            await Assert.That(transfers.Single(static x => x.Kind == PaydayTransferKind.MoveOn).Amount)
                .IsEqualTo(3_000m);

            await Assert.That(transfers.Single(static x => x.Kind == PaydayTransferKind.ToAccount).FromAccountId)
                .IsEqualTo(spending);
        }
    }

    [Test]
    public async Task HouseholdPay_ShownToWhoeverPaysInWhileLinked_AndTickedByTransfer()
    {
        // Arrange, Alex keeps 550 of 3,000 and Sam nothing of 2,000, with 400 going on to the saver
        SignedInUser alex = await RegisterUserAsync(firstName: "Alex");
        SignedInUser sam = await RegisterUserAsync(firstName: "Sam");
        await SeedAccountAsync(alex, "shared");
        await SeedAccountAsync(alex, "saver");
        ApiSession alexApi = ApiFor(alex);
        ISharingService samSharing = ApiFor(sam).Get<ISharingService>();
        IPaydayAllocationService samPayday = ApiFor(sam).Get<IPaydayAllocationService>();
        IPaydayAllocationService payday = alexApi.Get<IPaydayAllocationService>();
        IHouseholdMemberService household = alexApi.Get<IHouseholdMemberService>();

        InviteOutcome sent = await alexApi.Get<ISharingService>()
            .InviteAsync(new InviteToShare { Who = sam.Username }, CancellationToken);

        await samSharing.AcceptAsync(sent.Link!.Id, CancellationToken);

        HouseholdMember self = await household.UpdateOwnIncomeAsync(
            new UpdateOwnIncome { FollowsPay = false, MonthlyIncome = 3_000m }, CancellationToken);

        HouseholdMember partner = await household.AddHouseholdMemberAsync(
            new AddHouseholdMember { FirstName = "Sam", LastName = "Example", MonthlyIncome = 2_000m },
            CancellationToken);

        await household.LinkHouseholdMemberAsync(partner.Id, new LinkHouseholdMember { LinkId = sent.Link.Id },
            CancellationToken);

        SavePaydayAllocation allocation = new()
        {
            AccountId = Scenario.AccountMappings["shared"],
            Basis = AllocationBasis.HouseholdPay,
            Sharing = PotSharing.KeepSome,
            Payers = [new PaydayPayer { MemberId = self.Id, Kept = 550m }, new PaydayPayer { MemberId = partner.Id }],
            Lines =
            [
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Rainy day",
                    Destination = AllocationDestination.Account,
                    DestinationAccountId = Scenario.AccountMappings["saver"], Amount = AllocationAmount.Fixed,
                    Value = 400m
                }
            ]
        };

        // Act
        await payday.SaveAllocationAsync(allocation, CancellationToken);
        List<SharedPaydayAllocation> notShown = await samPayday.GetSharedWithYouAsync(CancellationToken);
        allocation.IsShownToPayers = true;
        await payday.SaveAllocationAsync(allocation, CancellationToken);

        YourPaydayAllocation ticked = await payday.TickTransferAsync(Scenario.AccountMappings["saver"],
            new TickPaydayLine { IsDone = true }, CancellationToken);

        List<SharedPaydayAllocation> shown = await samPayday.GetSharedWithYouAsync(CancellationToken);
        await samSharing.EndAsync(sent.Link.Id, CancellationToken);
        List<SharedPaydayAllocation> unlinked = await samPayday.GetSharedWithYouAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(notShown).IsEmpty();
            await Assert.That(ticked.Payday!.Amount).IsEqualTo(4_450m);
            await Assert.That(ticked.Payday.Lines[0].Progress).IsEqualTo(AllocationLineProgress.ByHand);
            await Assert.That(shown.Single().Payday.Transfers.Count).IsEqualTo(3);
            await Assert.That(shown[0].Payday.People.Single(static x => x.IsYou).PaysIn).IsEqualTo(2_000m);
            await Assert.That(unlinked).IsEmpty();
        }
    }

    private Task<TestingScenario> SeedAccountAsync(SignedInUser user, string account) =>
        Scenario.Do(s => s.BankConnectionScenario.WithConnection($"{account}-bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount(account, $"{account}-bank"));
}
