namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Works out a <see cref="PaydayAllocation"/> for a payday. Each line asks for an amount, then the lines are filled
/// in order until the money runs out, and a remainder line takes what's left.
/// </summary>
public static class PaydayAllocationCalculator
{
    /// <summary>
    /// Shares <paramref name="amount"/> out over <paramref name="lines"/>.
    /// </summary>
    /// <param name="amount">What there is to share out, 0 or more.</param>
    /// <param name="lines">The lines, in the order they're filled.</param>
    /// <param name="targets">The budgets, goals, debts and bills the lines can be for.</param>
    /// <param name="amountsThisMonth">Amounts set for this payday alone, by line, used in place of what the line asks.
    /// </param>
    public static AllocationResult Allocate(decimal amount, IReadOnlyList<AllocationLine> lines,
        AllocationTargets targets, IReadOnlyDictionary<Guid, decimal>? amountsThisMonth = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(targets);

        List<AllocatedLine> allocated = [];
        decimal remaining = amount;

        // The remainder goes last whatever its place, so it takes what every other line leaves
        foreach (AllocationLine line in lines.Where(static x => x.Kind != AllocationLineKind.Remainder))
        {
            Ask ask = AskFor(line, amount, targets);

            if (amountsThisMonth is not null && amountsThisMonth.TryGetValue(line.Id, out decimal thisMonth))
            {
                ask = ask with { Amount = Pennies(Math.Max(thisMonth, 0)) };
            }

            decimal given = Math.Min(ask.Amount, remaining);
            remaining -= given;
            allocated.Add(new AllocatedLine(line, ask.Name, ask.Amount, given, ask.IsMissing));
        }

        AllocationLine? remainder = lines.FirstOrDefault(static x => x.Kind == AllocationLineKind.Remainder);

        if (remainder is not null)
        {
            allocated.Add(new AllocatedLine(remainder, remainder.Name, remaining, remaining, IsMissing: false));
        }

        // Back in the user's order
        List<AllocatedLine> ordered = [.. lines.Select(line => allocated.Single(x => x.Line == line))];

        return new AllocationResult(amount, ordered);
    }

    /// <summary>
    /// What a line asks for, before the money is shared out.
    /// </summary>
    /// <param name="Amount">How much, to the penny.</param>
    /// <param name="Name">What it's for, null for bills, yearly costs and the remainder.</param>
    /// <param name="IsMissing">Whether its budget, goal or debt is gone.</param>
    private sealed record Ask(decimal Amount, string? Name, bool IsMissing);

    /// <summary>
    /// What <paramref name="line"/> asks for.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="amount">The whole amount, which a percentage of an elsewhere line is of.</param>
    /// <param name="targets">What lines can be for.</param>
    private static Ask AskFor(AllocationLine line, decimal amount, AllocationTargets targets)
    {
        Ask suggested = Suggested(line, targets);

        if (suggested.IsMissing)
        {
            return suggested;
        }

        decimal asked = line.Amount switch
        {
            AllocationAmount.Fixed => line.Value ?? 0,
            AllocationAmount.Percent => PercentOf(PercentBase(line, amount, suggested.Amount), line.Value ?? 0),
            _ => suggested.Amount
        };

        return suggested with { Amount = Pennies(Math.Max(asked, 0)) };
    }

    /// <summary>
    /// What a line's percentage is of. That's the whole amount for a line going elsewhere, otherwise what its
    /// budget, goal, debt or bills ask, so a household budget's line can ask for a share.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="amount">The whole amount.</param>
    /// <param name="suggested">What it would ask otherwise.</param>
    private static decimal PercentBase(AllocationLine line, decimal amount, decimal suggested)
    {
        if (line.Kind == AllocationLineKind.Elsewhere)
        {
            return amount;
        }

        return suggested;
    }

    /// <summary>
    /// What the line's budget, goal, debt or bills ask for.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="targets">What lines can be for.</param>
    private static Ask Suggested(AllocationLine line, AllocationTargets targets)
    {
        switch (line.Kind)
        {
            case AllocationLineKind.Budget:
                return BudgetAsk(line, targets);
            case AllocationLineKind.SavingsGoal:
                return GoalAsk(line, targets);
            case AllocationLineKind.Debt:
                return DebtAsk(line, targets);
            case AllocationLineKind.Bills:
                return new Ask(Math.Max(targets.BillsDue, 0), null, IsMissing: false);
            case AllocationLineKind.YearlyCosts:
                return new Ask(Math.Max(targets.YearlyCostsSetAside, 0), null, IsMissing: false);
            default:
                return new Ask(0, line.Name, IsMissing: false);
        }
    }

    /// <summary>
    /// A budget's limit, less what rollover carried in unless the line asks for the full limit. Overspending carried
    /// in adds to it.
    /// </summary>
    private static Ask BudgetAsk(AllocationLine line, AllocationTargets targets)
    {
        if (line.TargetId is not { } id || !targets.Budgets.TryGetValue(id, out AllocationBudget? budget))
        {
            return Missing(line);
        }

        decimal asked = budget.Limit;

        if (!line.FullLimit)
        {
            asked = budget.Limit - budget.CarriedIn;
        }

        return new Ask(Math.Max(asked, 0), budget.Name, IsMissing: false);
    }

    /// <summary>
    /// A goal's monthly contribution, nothing once it's reached. One saving for a one-off budget asks what that still
    /// needs instead.
    /// </summary>
    private static Ask GoalAsk(AllocationLine line, AllocationTargets targets)
    {
        if (line.TargetId is not { } id || !targets.Goals.TryGetValue(id, out AllocationGoal? goal))
        {
            return Missing(line);
        }

        if (goal.SetAside is { } setAside)
        {
            return new Ask(Math.Max(setAside, 0), goal.Name, IsMissing: false);
        }

        if (goal.IsReached)
        {
            return new Ask(0, goal.Name, IsMissing: false);
        }

        return new Ask(Math.Max(goal.MonthlyContribution, 0), goal.Name, IsMissing: false);
    }

    /// <summary>
    /// A debt's monthly payment, no more than what's still owed.
    /// </summary>
    private static Ask DebtAsk(AllocationLine line, AllocationTargets targets)
    {
        if (line.TargetId is not { } id || !targets.Debts.TryGetValue(id, out AllocationDebt? debt))
        {
            return Missing(line);
        }

        decimal asked = Math.Min(debt.MonthlyPayment, Math.Max(debt.Owed, 0));

        return new Ask(Math.Max(asked, 0), debt.Name, IsMissing: false);
    }

    /// <summary>
    /// A line whose budget, goal or debt is gone, asking nothing.
    /// </summary>
    private static Ask Missing(AllocationLine line) => new(0, line.Name, IsMissing: true);

    /// <summary>
    /// <paramref name="percent"/> of <paramref name="of"/>.
    /// </summary>
    private static decimal PercentOf(decimal of, decimal percent) => of * percent / 100;

    /// <summary>
    /// Rounded to the penny, halves away from zero.
    /// </summary>
    private static decimal Pennies(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
