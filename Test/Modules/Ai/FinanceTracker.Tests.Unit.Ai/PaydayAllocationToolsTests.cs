using System.Text.Json;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class PaydayAllocationToolsTests : AiToolTestBase
{
    private readonly IPaydayAllocationService _paydayAllocationService = Substitute.For<IPaydayAllocationService>();

    public PaydayAllocationToolsTests() => Services.AddSingleton(_paydayAllocationService);

    [Test]
    public async Task SetUp_GivesEachLineInOrderWithWhereItGoes()
    {
        // Arrange
        Returns(new YourPaydayAllocation
        {
            IsSetUp = true,
            AccountName = "Current",
            Basis = AllocationBasis.MovedIn,
            FromAccountName = "Main",
            Payday = new AllocatedPayday
            {
                PayDay = new DateOnly(2026, 11, 28),
                NextPayDay = new DateOnly(2026, 12, 31),
                Amount = 500m,
                ShortBy = 50m,
                Lines =
                [
                    new AllocatedPaydayLine
                    {
                        Kind = AllocationLineKind.Bills, Destination = AllocationDestination.StaysInAccount,
                        Asked = 300m, Given = 300m, Progress = AllocationLineProgress.NothingToMove
                    },
                    new AllocatedPaydayLine
                    {
                        Kind = AllocationLineKind.SavingsGoal, Name = "Holiday",
                        Destination = AllocationDestination.Account, DestinationAccountName = "Holiday saver",
                        Asked = 250m, Given = 200m, ShortBy = 50m, AmountThisMonth = 250m,
                        Progress = AllocationLineProgress.Seen, DoneOn = new DateOnly(2026, 11, 29)
                    }
                ]
            }
        });

        // Act
        JsonElement allocation = await CallAsync("get_payday_allocation");

        // Assert
        JsonElement[] lines = [.. allocation.GetProperty("lines").EnumerateArray()];

        using (Assert.Multiple())
        {
            await Assert.That(allocation.GetProperty("sharedOut").GetString()).IsEqualTo("Money moved in from Main");
            await Assert.That(allocation.GetProperty("amount").GetDecimal()).IsEqualTo(500m);
            await Assert.That(allocation.GetProperty("shortBy").GetDecimal()).IsEqualTo(50m);
            await Assert.That(lines[0].GetProperty("line").GetString()).IsEqualTo("Bills due before next payday");
            await Assert.That(lines[0].GetProperty("goesTo").GetString()).IsEqualTo("Stays in Current");
            await Assert.That(lines[0].TryGetProperty("shortBy", out _)).IsFalse();
            await Assert.That(lines[1].GetProperty("position").GetInt32()).IsEqualTo(2);
            await Assert.That(lines[1].GetProperty("goesTo").GetString()).IsEqualTo("To Holiday saver");
            await Assert.That(lines[1].GetProperty("progress").GetString()).IsEqualTo("Seen");
            await Assert.That(lines[1].GetProperty("amountForThisPaydayOnly").GetBoolean()).IsTrue();
        }
    }

    [Test]
    public async Task NotSetUp_SaysSoWithoutTheSuggestion()
    {
        // Arrange
        Returns(new YourPaydayAllocation
        {
            IsSetUp = false,
            Payday = new AllocatedPayday { Lines = [new AllocatedPaydayLine { Name = "Suggested" }] }
        });

        // Act
        JsonElement allocation = await CallAsync("get_payday_allocation");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.GetProperty("note").GetString()).Contains("hasn't set up a payday allocation");
            await Assert.That(allocation.GetProperty("lines").GetArrayLength()).IsEqualTo(0);
        }
    }

    private void Returns(YourPaydayAllocation allocation) =>
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(allocation);

    [Test]
    public async Task HouseholdsPay_SaysWhoPaysInAndWhatsStillToMove()
    {
        // Arrange
        Returns(new YourPaydayAllocation
        {
            IsSetUp = true,
            Basis = AllocationBasis.HouseholdPay,
            Payday = new AllocatedPayday
            {
                People = [new PaydayPerson { Name = "Alex", Income = 3_000m, PaysIn = 2_450m }],
                Transfers =
                [
                    new PaydayTransfer
                    {
                        FromAccountName = "Joint", ToAccountName = "Holiday saver", Amount = 400m, Moved = 100m
                    },
                    new PaydayTransfer { ToAccountName = "Joint", Progress = AllocationLineProgress.Seen }
                ]
            }
        });

        // Act
        JsonElement allocation = await CallAsync("get_payday_allocation");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.GetProperty("payingIn")[0].GetString())
                .IsEqualTo("Alex is paid 3000 and pays in 2450");

            await Assert.That(allocation.GetProperty("transfersToMake").GetArrayLength()).IsEqualTo(1);

            await Assert.That(allocation.GetProperty("transfersToMake")[0].GetString())
                .IsEqualTo("300 to Holiday saver from Joint");
        }
    }
}
