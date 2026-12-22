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
