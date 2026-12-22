using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Client.PaydayAllocations;

/// <summary>
/// Payday allocations for the pages tests.
/// </summary>
internal static class YourPaydayAllocations
{
    public static readonly Guid AccountId = Guid.NewGuid();
    public static readonly Guid SaverId = Guid.NewGuid();
    public static readonly Guid FoodId = Guid.NewGuid();
    public static readonly Guid BillsLineId = Guid.NewGuid();
    public static readonly Guid FoodLineId = Guid.NewGuid();
    public static readonly Guid RestLineId = Guid.NewGuid();

    /// <summary>
    /// What's offered to choose from, the current account, a saver and the Food budget.
    /// </summary>
    public static PaydayAllocationChoices Choices() => new()
    {
        Accounts =
        [
            new PaydayAllocationChoice { Id = AccountId, Name = "Current account" },
            new PaydayAllocationChoice { Id = SaverId, Name = "Holiday saver" }
        ],
        Budgets = [new PaydayAllocationChoice { Id = FoodId, Name = "Food" }]
    };

    /// <summary>
    /// £2,400 of pay on 1 November. Bills get £500, Food £300, what's left £1,600 to the saver.
    /// </summary>
    public static YourPaydayAllocation SetUp() => new()
    {
        IsSetUp = true,
        AccountId = AccountId,
        AccountName = "Current account",
        Basis = AllocationBasis.Pay,
        Lines =
        [
            new PaydayAllocationLine { Id = BillsLineId, Kind = AllocationLineKind.Bills },
            new PaydayAllocationLine { Id = FoodLineId, Kind = AllocationLineKind.Budget, TargetId = FoodId },
            new PaydayAllocationLine
            {
                Id = RestLineId, Kind = AllocationLineKind.Remainder, Destination = AllocationDestination.Account,
                DestinationAccountId = SaverId
            }
        ],
        Payday = new AllocatedPayday
        {
            PayDay = new DateOnly(2026, 11, 1),
            NextPayDay = new DateOnly(2026, 12, 1),
            Amount = 2_400m,
            Lines =
            [
                Allocated(BillsLineId, AllocationLineKind.Bills, null, 500m),
                Allocated(FoodLineId, AllocationLineKind.Budget, "Food", 300m),
                Allocated(RestLineId, AllocationLineKind.Remainder, null, 1_600m, "Holiday saver")
            ]
        }
    };

    /// <summary>
    /// The same lines, suggested rather than set up.
    /// </summary>
    public static YourPaydayAllocation Suggested()
    {
        YourPaydayAllocation setUp = SetUp();

        return new YourPaydayAllocation
        {
            AccountId = setUp.AccountId,
            AccountName = setUp.AccountName,
            Basis = setUp.Basis,
            Lines = setUp.Lines,
            Payday = setUp.Payday
        };
    }

    /// <summary>
    /// A line worked out, given all it asks.
    /// </summary>
    private static AllocatedPaydayLine Allocated(Guid lineId, AllocationLineKind kind, string? name, decimal given,
        string? toAccount = null) => new()
    {
        LineId = lineId,
        Kind = kind,
        Name = name,
        Destination = toAccount is null ? AllocationDestination.StaysInAccount : AllocationDestination.Account,
        DestinationAccountName = toAccount,
        Asked = given,
        Given = given,
        Progress = toAccount is null ? AllocationLineProgress.NothingToMove : AllocationLineProgress.Waiting
    };
}
