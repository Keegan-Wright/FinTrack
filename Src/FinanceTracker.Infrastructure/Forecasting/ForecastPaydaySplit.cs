using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Domain.Forecasting;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <summary>
/// What the user's payday allocation puts in a forecast. That's each line moving money out of the account it arrives
/// in, to another of their accounts or somewhere FinTrack doesn't see. Lines whose money stays in the account are
/// already counted by the bills and budgets they're for.
/// </summary>
internal static class ForecastPaydaySplit
{
    /// <summary>
    /// The allocation's lines moving money out, this payday's still waiting landing today and each line again on
    /// every payday ahead, for what it gets this payday. Nothing when no allocation is set up.
    /// </summary>
    /// <param name="allocation">The user's allocation, worked out for this payday.</param>
    /// <param name="paydays">The paydays ahead.</param>
    /// <param name="today">Today where the user is.</param>
    public static IEnumerable<ForecastItem> Items(YourPaydayAllocation allocation, IReadOnlyList<DateOnly> paydays,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(allocation);
        ArgumentNullException.ThrowIfNull(paydays);

        if (!allocation.IsSetUp || allocation.Payday is not { } payday)
        {
            yield break;
        }

        if (allocation.Basis == AllocationBasis.HouseholdPay)
        {
            foreach (ForecastItem item in payday.Transfers.SelectMany(x => TransferItems(allocation, x, paydays, today)))
            {
                yield return item;
            }

            yield break;
        }

        Dictionary<Guid, PaydayAllocationLine> lines = allocation.Lines.ToDictionary(static x => x.Id);

        foreach (AllocatedPaydayLine line in payday.Lines.Where(static x =>
                     x.Given > 0 && x.Destination != AllocationDestination.StaysInAccount))
        {
            Guid? movedTo = null;

            if (line.Destination == AllocationDestination.Account)
            {
                movedTo = lines.GetValueOrDefault(line.LineId)?.DestinationAccountId;
            }

            string name = NameOf(line);

            if (line.Progress == AllocationLineProgress.Waiting)
            {
                yield return new ForecastItem(today, allocation.AccountId, -line.Given, name,
                    ForecastItemKind.PaydaySplit, movedTo);
            }

            foreach (DateOnly next in paydays)
            {
                yield return new ForecastItem(next, allocation.AccountId, -line.Given, name,
                    ForecastItemKind.PaydaySplit, movedTo);
            }
        }
    }

    /// <summary>
    /// One transfer of the household's pay, what's still to move of it today and all of it on every payday ahead.
    /// </summary>
    /// <param name="allocation">The user's allocation.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="paydays">The paydays ahead.</param>
    /// <param name="today">Today where the user is.</param>
    private static IEnumerable<ForecastItem> TransferItems(YourPaydayAllocation allocation, PaydayTransfer transfer,
        IReadOnlyList<DateOnly> paydays, DateOnly today)
    {
        decimal stillToMove = transfer.Amount - transfer.Moved;

        if (transfer.Progress == AllocationLineProgress.Waiting && stillToMove > 0)
        {
            yield return TransferItem(allocation, transfer, stillToMove, today);
        }

        foreach (DateOnly next in paydays)
        {
            yield return TransferItem(allocation, transfer, transfer.Amount, next);
        }
    }

    /// <summary>
    /// A transfer on a day. Only the user's own pay is forecast, so someone else paying in is new money into the shared
    /// account rather than a move from theirs, which would look as if it were running out.
    /// </summary>
    /// <param name="allocation">The user's allocation.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="amount">How much moves.</param>
    /// <param name="on">The day.</param>
    private static ForecastItem TransferItem(YourPaydayAllocation allocation, PaydayTransfer transfer, decimal amount,
        DateOnly on)
    {
        if (transfer.Kind != PaydayTransferKind.PayIn)
        {
            return new ForecastItem(on, transfer.FromAccountId ?? allocation.AccountId, -amount,
                transfer.ToAccountName ?? NameOf(transfer),
                ForecastItemKind.PaydaySplit, transfer.ToAccountId);
        }

        string name = $"{transfer.PersonName} paying in";
        bool isYou = allocation.Payday!.People.Exists(x => x.IsYou && x.MemberId == transfer.Id);

        if (isYou && transfer.FromAccountId is { } from)
        {
            return new ForecastItem(on, from, -amount, name, ForecastItemKind.PaydaySplit, allocation.AccountId);
        }

        return new ForecastItem(on, allocation.AccountId, amount, name, ForecastItemKind.PaydaySplit);
    }

    /// <summary>
    /// What a transfer off FinTrack is called, the line it's for.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    private static string NameOf(PaydayTransfer transfer) => transfer.For.FirstOrDefault()?.Name ?? "Payday";

    /// <summary>
    /// What a line is called, as the payday allocation page shows it.
    /// </summary>
    /// <param name="line">The line worked out.</param>
    private static string NameOf(AllocatedPaydayLine line)
    {
        if (!string.IsNullOrWhiteSpace(line.Name))
        {
            return line.Name;
        }

        if (line.Kind == AllocationLineKind.Bills)
        {
            return "Bills";
        }

        if (line.Kind == AllocationLineKind.YearlyCosts)
        {
            return "Yearly costs";
        }

        return "What's left";
    }
}
