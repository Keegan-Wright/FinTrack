using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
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

    private Task<TestingScenario> SeedAccountAsync(SignedInUser user, string account) =>
        Scenario.Do(s => s.BankConnectionScenario.WithConnection($"{account}-bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount(account, $"{account}-bank"));
}
