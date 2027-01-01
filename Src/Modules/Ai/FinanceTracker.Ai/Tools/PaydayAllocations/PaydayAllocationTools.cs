using System.ComponentModel;
using System.Globalization;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.PaydayAllocations;

/// <summary>
/// Tools for the user's payday allocation.
/// </summary>
/// <param name="paydayAllocationService">Reads the allocation, the same as the payday allocation page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class PaydayAllocationTools(IPaydayAllocationService paydayAllocationService, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with no allocation set up.
    /// </summary>
    private const string NotSetUp =
        "The user hasn't set up a payday allocation. Say that, and that it's set up on the Payday allocation page.";

    /// <summary>
    /// Goes with an allocation, saying how to read it.
    /// </summary>
    private const string HowToRead =
        "Lines are filled top first, so when the money runs out the lower lines are short. Progress: Waiting means " +
        "the money still has to be moved, NothingToMove means it stays in the account or the line gets nothing, " +
        "Seen means a matching transfer or payment was seen, ByHand means the user ticked it off. " +
        ToolText.FromPeople;

    /// <summary>
    /// This payday's allocation.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_payday_allocation")]
    [Description("Shows how the user shares out each payday's money: the amount this payday, each line in order " +
        "with what it asks for, gets and how short it is, where its money goes, whether it's been moved yet, and " +
        "what's left to assign.")]
    public async Task<PaydayAllocationSummary> GetPaydayAllocationAsync(CancellationToken cancellationToken = default)
    {
        YourPaydayAllocation allocation = await paydayAllocationService.GetAllocationAsync(cancellationToken);
        string link = pageLinks.For(ToolLinks.PaydayAllocation);

        if (!allocation.IsSetUp || allocation.Payday is not { } payday)
        {
            return new PaydayAllocationSummary(false, [], NotSetUp, link);
        }

        List<PaydayLineFound> lines = [];
        string paidFrom = allocation.AccountName;

        if (allocation.RestAccountId is not null)
        {
            paidFrom = allocation.RestAccountName;
        }

        for (int i = 0; i < payday.Lines.Count; i++)
        {
            lines.Add(ToFound(i + 1, payday.Lines[i], paidFrom));
        }

        return new PaydayAllocationSummary(true, lines, HowToRead, link)
        {
            PayDay = payday.PayDay,
            NextPayDay = payday.NextPayDay,
            Account = allocation.AccountName,
            SharedOut = SharedOut(allocation),
            Amount = payday.Amount,
            AmountIsExpected = payday.IsExpected,
            Left = payday.Left,
            ShortBy = PositiveOrNull(payday.ShortBy),
            IsDone = payday.IsDone,
            PayingIn = PayingIn(payday),
            TransfersToMake = TransfersToMake(payday)
        };
    }

    /// <summary>
    /// What a model sees of a line.
    /// </summary>
    /// <param name="position">Where it comes, from 1.</param>
    /// <param name="line">The line worked out.</param>
    /// <param name="accountName">The account the lines are paid from.</param>
    private static PaydayLineFound ToFound(int position, AllocatedPaydayLine line, string accountName) =>
        new(position, LineName(line), line.Kind, GoesTo(line, accountName), line.Asked, line.Given, line.Progress)
        {
            ShortBy = PositiveOrNull(line.ShortBy),
            DoneOn = line.DoneOn,
            AmountForThisPaydayOnly = line.AmountThisMonth is not null,
            IsMissing = line.IsMissing
        };

    /// <summary>
    /// What a line is called, as the page shows it.
    /// </summary>
    /// <param name="line">The line worked out.</param>
    private static string LineName(AllocatedPaydayLine line)
    {
        if (!string.IsNullOrWhiteSpace(line.Name))
        {
            return line.Name;
        }

        return line.Kind switch
        {
            AllocationLineKind.Bills => "Bills due before next payday",
            AllocationLineKind.YearlyCosts => "Put aside for yearly costs",
            AllocationLineKind.Remainder => "What's left",
            _ => line.Kind.ToString()
        };
    }

    /// <summary>
    /// Where a line's money goes, e.g. <c>To Holiday saver</c>.
    /// </summary>
    /// <param name="line">The line worked out.</param>
    /// <param name="accountName">The account the lines are paid from.</param>
    private static string GoesTo(AllocatedPaydayLine line, string accountName)
    {
        if (line.Destination == AllocationDestination.OffFinTrack)
        {
            return "Off FinTrack, somewhere FinTrack doesn't see";
        }

        if (line.Destination == AllocationDestination.Account)
        {
            return $"To {line.DestinationAccountName ?? "an account that's gone"}";
        }

        return $"Stays in {accountName}";
    }

    /// <summary>
    /// What's shared out each payday, e.g. <c>Money moved in from Current account</c>.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    private static string SharedOut(YourPaydayAllocation allocation) => allocation.Basis switch
    {
        AllocationBasis.FixedAmount => "A fixed amount moved in each payday",
        AllocationBasis.AllMoneyIn => "All money in on payday",
        AllocationBasis.MovedIn => $"Money moved in from {allocation.FromAccountName}",
        AllocationBasis.HouseholdPay => "The household's pay, paid into one shared account",
        _ => "Their pay"
    };

    /// <summary>
    /// What each person pays in, e.g. <c>Alex is paid 3000 and pays in 2450</c>, null unless it's the household's pay.
    /// </summary>
    /// <param name="payday">This payday.</param>
    private static List<string>? PayingIn(AllocatedPayday payday)
    {
        if (payday.People.Count == 0)
        {
            return null;
        }

        return
        [
            .. payday.People.Select(static x =>
                string.Create(CultureInfo.InvariantCulture, $"{x.Name} is paid {x.Income} and pays in {x.PaysIn}"))
        ];
    }

    /// <summary>
    /// The transfers still to make, e.g. <c>400 to Holiday saver from Joint</c>, null unless it's the household's pay.
    /// </summary>
    /// <param name="payday">This payday.</param>
    private static List<string>? TransfersToMake(AllocatedPayday payday)
    {
        if (payday.People.Count == 0)
        {
            return null;
        }

        return
        [
            .. payday.Transfers.Where(static x => x.Progress == AllocationLineProgress.Waiting).Select(static x =>
                string.Create(CultureInfo.InvariantCulture,
                    $"{x.Amount - x.Moved} to {x.ToAccountName ?? "somewhere off FinTrack"}{From(x)}"))
        ];
    }

    /// <summary>
    /// The account a transfer leaves, e.g. <c> from Joint</c>, nothing when FinTrack doesn't see it.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    private static string From(PaydayTransfer transfer)
    {
        if (string.IsNullOrEmpty(transfer.FromAccountName))
        {
            return string.Empty;
        }

        return $" from {transfer.FromAccountName}";
    }

    /// <summary>
    /// The amount when it's over nothing, otherwise null so it's left out.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static decimal? PositiveOrNull(decimal amount) => amount > 0 ? amount : null;
}
