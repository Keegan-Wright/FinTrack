namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Shares out a household's pay. Each person pays into one shared account, the lines are filled from it by
/// <see cref="PaydayAllocationCalculator"/>, and the money that has to move is put into as few transfers as it takes.
/// </summary>
public static class HouseholdPotCalculator
{
    /// <summary>
    /// A penny, the smallest amount that can be moved.
    /// </summary>
    private const decimal Penny = 0.01m;

    /// <summary>
    /// Shares out what <paramref name="earners"/> are paid over <paramref name="lines"/>.
    /// </summary>
    /// <param name="accountId">The shared account.</param>
    /// <param name="sharing">How the household shares its costs.</param>
    /// <param name="earners">Who pays in.</param>
    /// <param name="lines">The lines, in the order they're filled.</param>
    /// <param name="targets">What the lines can be for.</param>
    /// <param name="amountsThisMonth">Amounts set for this payday alone, by line.</param>
    public static HouseholdPot Share(Guid accountId, PotSharing sharing, IReadOnlyList<PotEarner> earners,
        IReadOnlyList<AllocationLine> lines, AllocationTargets targets,
        IReadOnlyDictionary<Guid, decimal>? amountsThisMonth = null)
    {
        ArgumentNullException.ThrowIfNull(earners);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(targets);

        List<PotShare> shares;
        AllocationResult result;

        if (sharing == PotSharing.KeepSome)
        {
            shares = [.. earners.Select(static x => new PotShare(x, Math.Max(x.Income - x.Payer.Kept, 0)))];

            result = PaydayAllocationCalculator.Allocate(shares.Sum(static x => x.PaysIn), lines, targets,
                amountsThisMonth);
        }
        else
        {
            result = OnlyWhatsAsked(PaydayAllocationCalculator.Allocate(earners.Sum(static x => x.Income), lines,
                targets, amountsThisMonth));

            shares = Split(result.Amount, sharing, earners);
        }

        List<AllocationTransfer> transfers =
        [
            .. PayingIn(accountId, shares),
            .. PayingOut(accountId, result, targets)
        ];

        return new HouseholdPot(shares, result, transfers);
    }

    /// <summary>
    /// <paramref name="everything"/> with only what the lines were given paid in. The line taking what's left gets
    /// nothing, as what's left stays with each person.
    /// </summary>
    /// <param name="everything">All of everyone's pay over the lines.</param>
    private static AllocationResult OnlyWhatsAsked(AllocationResult everything)
    {
        List<AllocatedLine> lines = [];

        foreach (AllocatedLine line in everything.Lines)
        {
            if (line.Line.Kind == AllocationLineKind.Remainder)
            {
                lines.Add(line with { Asked = 0, Given = 0 });
            }
            else
            {
                lines.Add(line);
            }
        }

        return new AllocationResult(lines.Sum(static x => x.Given), lines);
    }

    /// <summary>
    /// Splits <paramref name="needed"/> over <paramref name="earners"/>. Someone whose share is more than they're paid
    /// pays in all of it, and the others cover the rest.
    /// </summary>
    /// <param name="needed">What the lines need, no more than everyone's pay together.</param>
    /// <param name="sharing">By income or evenly.</param>
    /// <param name="earners">Who pays in.</param>
    private static List<PotShare> Split(decimal needed, PotSharing sharing, IReadOnlyList<PotEarner> earners)
    {
        decimal[] paysIn = new decimal[earners.Count];
        List<int> sharingIt = [.. Enumerable.Range(0, earners.Count).Where(x => earners[x].Income > 0)];
        decimal remaining = needed;

        while (sharingIt.Count > 0)
        {
            decimal weights = sharingIt.Sum(x => WeightOf(earners[x], sharing));
            decimal toShare = remaining;

            List<int> runOut =
            [
                .. sharingIt.Where(x => toShare * WeightOf(earners[x], sharing) / weights > earners[x].Income)
            ];

            if (runOut.Count == 0)
            {
                foreach (int index in sharingIt)
                {
                    paysIn[index] = WholePennies(toShare * WeightOf(earners[index], sharing) / weights);
                    remaining -= paysIn[index];
                }

                break;
            }

            foreach (int index in runOut)
            {
                paysIn[index] = earners[index].Income;
                remaining -= paysIn[index];
                sharingIt.Remove(index);
            }
        }

        // The pennies rounding left over, one each to whoever can still pay
        for (int index = 0; remaining >= Penny && index < earners.Count; index++)
        {
            if (paysIn[index] + Penny <= earners[index].Income)
            {
                paysIn[index] += Penny;
                remaining -= Penny;
            }
        }

        return [.. earners.Select((earner, index) => new PotShare(earner, paysIn[index]))];
    }

    /// <summary>
    /// How much of the split falls to <paramref name="earner"/> next to the others.
    /// </summary>
    /// <param name="earner">Who pays in.</param>
    /// <param name="sharing">By income or evenly.</param>
    private static decimal WeightOf(PotEarner earner, PotSharing sharing)
    {
        if (sharing == PotSharing.ByIncome)
        {
            return earner.Income;
        }

        return 1;
    }

    /// <summary>
    /// Each person's transfer into the shared account. Nothing to move for someone paid straight into it.
    /// </summary>
    /// <param name="accountId">The shared account.</param>
    /// <param name="shares">What each person pays in.</param>
    private static IEnumerable<AllocationTransfer> PayingIn(Guid accountId, List<PotShare> shares) => shares
        .Where(x => x.PaysIn > 0 && x.Earner.Payer.AccountId != accountId)
        .Select(x => new AllocationTransfer(x.Earner.Payer.MemberId, AllocationTransferKind.PayIn,
            x.Earner.Payer.AccountId, accountId, x.PaysIn, []));

    /// <summary>
    /// The transfers out of the shared account. One for each account money goes to, whichever lines it's for, and one
    /// for each line going off FinTrack.
    /// </summary>
    /// <param name="accountId">The shared account.</param>
    /// <param name="result">The lines filled.</param>
    /// <param name="targets">What the lines are for.</param>
    private static List<AllocationTransfer> PayingOut(Guid accountId, AllocationResult result,
        AllocationTargets targets)
    {
        List<AllocationTransfer> offFinTrack = [];
        List<(Guid AccountId, AllocationTransferPart Part)> toAccounts = [];

        foreach (AllocatedLine line in result.Lines.Where(static x => x.Given > 0))
        {
            if (line.Line.Destination == AllocationDestination.OffFinTrack)
            {
                offFinTrack.Add(new AllocationTransfer(line.Line.Id, AllocationTransferKind.OffFinTrack, accountId,
                    ToAccountId: null, line.Given, [new AllocationTransferPart(line.Line.Id, line.Given)]));

                continue;
            }

            toAccounts.AddRange(AccountsFor(line, accountId, targets)
                .Select(x => (x.Key, new AllocationTransferPart(line.Line.Id, x.Value))));
        }

        return
        [
            .. toAccounts.GroupBy(static x => x.AccountId, static x => x.Part).Select(x => new AllocationTransfer(x.Key,
                AllocationTransferKind.ToAccount, accountId, x.Key, x.Sum(static part => part.Amount), [.. x])),
            .. offFinTrack
        ];
    }

    /// <summary>
    /// The accounts a line's money leaves the shared account for, and how much to each, empty when it all stays. Bills
    /// go to the accounts they're paid from, those paid from the shared account covered first.
    /// </summary>
    /// <param name="line">The line, not one going off FinTrack.</param>
    /// <param name="accountId">The shared account.</param>
    /// <param name="targets">What the lines are for.</param>
    private static Dictionary<Guid, decimal> AccountsFor(AllocatedLine line, Guid accountId,
        AllocationTargets targets)
    {
        if (line.Line.DestinationAccountId is { } destination)
        {
            if (destination == accountId)
            {
                return [];
            }

            return new Dictionary<Guid, decimal> { [destination] = line.Given };
        }

        if (line.Line.Kind != AllocationLineKind.Bills)
        {
            return [];
        }

        Dictionary<Guid, decimal> accounts = [];
        decimal remaining = Math.Max(line.Given - targets.BillsByAccount.GetValueOrDefault(accountId), 0);

        IEnumerable<KeyValuePair<Guid, decimal>> billsElsewhere = targets.BillsByAccount
            .Where(x => x.Key != accountId)
            .OrderByDescending(static x => x.Value)
            .ThenBy(static x => x.Key);

        foreach ((Guid paidFrom, decimal due) in billsElsewhere)
        {
            decimal given = Math.Min(due, remaining);

            if (given > 0)
            {
                accounts[paidFrom] = given;
                remaining -= given;
            }
        }

        return accounts;
    }

    /// <summary>
    /// <paramref name="amount"/> rounded down to the penny.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static decimal WholePennies(decimal amount) => Math.Round(amount, 2, MidpointRounding.ToZero);
}
