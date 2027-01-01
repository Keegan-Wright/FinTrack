using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Client.Components.PaydayAllocations;

/// <summary>
/// What a payday allocation line is called and where its money goes, from the line worked out when there is one,
/// otherwise from what the user can choose.
/// </summary>
public static class AllocationLineNames
{
    /// <summary>
    /// What a line is called. That's its budget's, goal's or debt's name, its own, or what its kind is called.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="allocated">The line worked out, null when there's nothing to work it out for yet.</param>
    /// <param name="choices">What the user can choose, null until loaded.</param>
    public static string NameOf(PaydayAllocationLine line, AllocatedPaydayLine? allocated,
        PaydayAllocationChoices? choices)
    {
        if (allocated?.Name is { Length: > 0 } worked)
        {
            return worked;
        }

        if (line.Name is { Length: > 0 } own)
        {
            return own;
        }

        if (ChoiceName(line, choices) is { } chosen)
        {
            return chosen;
        }

        return PaydayAllocationText.UnnamedLine(line.Kind);
    }

    /// <summary>
    /// Where a line's money goes, e.g. <c>To Holiday saver</c>, and the asset it goes into for one tied to an asset.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="allocated">The line worked out, null when there's nothing to work it out for yet.</param>
    /// <param name="allocation">The allocation the line is in.</param>
    /// <param name="choices">What the user can choose, null until loaded.</param>
    public static string DestinationOf(PaydayAllocationLine line, AllocatedPaydayLine? allocated,
        YourPaydayAllocation allocation, PaydayAllocationChoices? choices)
    {
        string? accountName = allocated?.DestinationAccountName;

        if (accountName is null && line.DestinationAccountId is { } accountId)
        {
            accountName = choices?.Accounts.Find(x => x.Id == accountId)?.Name;
        }

        bool goesWithEachBill = allocation.Basis == AllocationBasis.HouseholdPay &&
                                line is { Kind: AllocationLineKind.Bills,
                                    Destination: AllocationDestination.StaysInAccount };

        if (goesWithEachBill)
        {
            return "To the accounts they're paid from";
        }

        string paidFrom = "the account it arrives in";

        if (allocation.RestAccountId is not null || allocation is { AccountName.Length: > 0 })
        {
            paidFrom = PaydayAllocationText.LinesAccountName(allocation);
        }

        string destination = PaydayAllocationText.Destination(line.Destination, accountName, paidFrom);

        if (line.Kind != AllocationLineKind.Elsewhere || line.TargetId is not { } assetId)
        {
            return destination;
        }

        string? assetName = choices?.Assets.Find(x => x.Id == assetId)?.Name;

        return $"{destination} · {PaydayAllocationText.IntoAsset(assetName)}";
    }

    /// <summary>
    /// The name of a line's budget, goal or debt from those the user can choose, null when it has none or it's gone.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="choices">What the user can choose, null until loaded.</param>
    private static string? ChoiceName(PaydayAllocationLine line, PaydayAllocationChoices? choices)
    {
        if (choices is null || line.TargetId is not { } targetId)
        {
            return null;
        }

        List<PaydayAllocationChoice> targets = line.Kind switch
        {
            AllocationLineKind.Budget => choices.Budgets,
            AllocationLineKind.SavingsGoal => choices.SavingsGoals,
            AllocationLineKind.Debt => choices.Debts,
            _ => []
        };

        return targets.Find(x => x.Id == targetId)?.Name;
    }
}
