using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Client.PaydayAllocations;

/// <summary>
/// Payday allocations for the pages tests.
/// </summary>
internal static class YourPaydayAllocationsTests
{
    public static readonly Guid AccountId = Guid.NewGuid();
    public static readonly Guid SaverId = Guid.NewGuid();
    public static readonly Guid FoodId = Guid.NewGuid();
    public static readonly Guid BillsLineId = Guid.NewGuid();
    public static readonly Guid FoodLineId = Guid.NewGuid();
    public static readonly Guid RestLineId = Guid.NewGuid();
    public static readonly Guid AlexId = Guid.NewGuid();
    public static readonly Guid SamId = Guid.NewGuid();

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
        Budgets = [new PaydayAllocationChoice { Id = FoodId, Name = "Food" }],
        People =
        [
            new PaydayPersonChoice
            {
                MemberId = AlexId, Name = "Alex", IsYou = true, Monthly = 3_000m, AccountId = AccountId
            },
            new PaydayPersonChoice { MemberId = SamId, Name = "Sam", Monthly = 2_000m }
        ]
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
    /// Alex and Sam's pay into the joint account. £2,450 from Alex, £2,000 from Sam, £400 on to the saver.
    /// </summary>
    public static YourPaydayAllocation Household() => new()
    {
        IsSetUp = true,
        AccountId = AccountId,
        AccountName = "Joint",
        Basis = AllocationBasis.HouseholdPay,
        Sharing = PotSharing.KeepSome,
        Payers = [new PaydayPayer { MemberId = AlexId, Kept = 550m }, new PaydayPayer { MemberId = SamId }],
        IsShownToPayers = true,
        Lines =
        [
            new PaydayAllocationLine { Id = BillsLineId, Kind = AllocationLineKind.Bills },
            new PaydayAllocationLine
            {
                Id = FoodLineId, Kind = AllocationLineKind.Budget, TargetId = FoodId,
                Destination = AllocationDestination.Account, DestinationAccountId = SaverId
            }
        ],
        Payday = new AllocatedPayday
        {
            PayDay = new DateOnly(2026, 11, 1),
            NextPayDay = new DateOnly(2026, 12, 1),
            Amount = 4_450m,
            Left = 3_050m,
            People =
            [
                new PaydayPerson
                {
                    MemberId = AlexId, Name = "Alex", IsYou = true, Income = 3_000m, PaysIn = 2_450m, Keeps = 550m,
                    OwnBills = 600m, PayAccountName = "Current",
                    OwnBillsDue =
                    [
                        new PaydayBill { Name = "Phone", Due = new DateOnly(2026, 11, 3), Amount = 200m },
                        new PaydayBill { Name = "Car", Due = new DateOnly(2026, 11, 20), Amount = 400m }
                    ]
                },
                new PaydayPerson { MemberId = SamId, Name = "Sam", Income = 2_000m, PaysIn = 2_000m }
            ],
            Transfers =
            [
                new PaydayTransfer
                {
                    Id = AlexId, Kind = PaydayTransferKind.PayIn, PersonName = "Alex", FromAccountName = "Current",
                    Amount = 2_450m
                },
                new PaydayTransfer
                {
                    Id = SamId, Kind = PaydayTransferKind.PayIn, PersonName = "Sam", Amount = 2_000m, Moved = 500m
                },
                new PaydayTransfer
                {
                    Id = SaverId, Kind = PaydayTransferKind.ToAccount, ToAccountId = SaverId,
                    ToAccountName = "Holiday saver", ToBankName = "Example Bank", Amount = 400m,
                    For = [new PaydayTransferPart { Kind = AllocationLineKind.Budget, Name = "Food", Amount = 400m }]
                }
            ],
            Lines =
            [
                Allocated(BillsLineId, AllocationLineKind.Bills, null, 1_000m),
                Allocated(FoodLineId, AllocationLineKind.Budget, "Food", 400m, "Holiday saver")
            ]
        }
    };

    /// <summary>
    /// The household's pay with £3,450 moving on from Joint to Spending, and Food paid from there.
    /// </summary>
    public static YourPaydayAllocation HouseholdMovingOn()
    {
        YourPaydayAllocation household = Household();
        AllocatedPayday payday = household.Payday!;
        Guid spendingId = Guid.NewGuid();

        return new YourPaydayAllocation
        {
            IsSetUp = true,
            AccountId = household.AccountId,
            AccountName = household.AccountName,
            Basis = household.Basis,
            Sharing = household.Sharing,
            Payers = household.Payers,
            RestAccountId = spendingId,
            RestAccountName = "Spending",
            Lines =
            [
                household.Lines[0],
                new PaydayAllocationLine { Id = RestLineId, Kind = AllocationLineKind.YearlyCosts }
            ],
            Payday = new AllocatedPayday
            {
                PayDay = payday.PayDay,
                NextPayDay = payday.NextPayDay,
                Amount = payday.Amount,
                Left = payday.Left,
                People = payday.People,
                Lines = payday.Lines,
                Transfers =
                [
                    payday.Transfers[0],
                    payday.Transfers[1],
                    new PaydayTransfer
                    {
                        Id = spendingId, Kind = PaydayTransferKind.MoveOn, FromAccountName = household.AccountName,
                        ToAccountId = spendingId, ToAccountName = "Spending", Amount = 3_450m
                    },
                    payday.Transfers[2]
                ]
            }
        };
    }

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
