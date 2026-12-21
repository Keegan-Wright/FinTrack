using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.PaydayAllocations;

namespace FinanceTracker.Client.Components.PaydayAllocations;

/// <summary>
/// How a payday allocation reads on the page, the dashboard and the Budgets page.
/// </summary>
public static class PaydayAllocationText
{
    /// <summary>
    /// What a kind of line is called.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string KindName(AllocationLineKind kind) => kind switch
    {
        AllocationLineKind.Budget => "Budget",
        AllocationLineKind.SavingsGoal => "Savings goal",
        AllocationLineKind.Debt => "Debt",
        AllocationLineKind.Bills => "Bills",
        AllocationLineKind.Elsewhere => "Somewhere else",
        AllocationLineKind.YearlyCosts => "Yearly costs",
        _ => "What's left"
    };

    /// <summary>
    /// What a line with no name of its own is called, the bills, yearly costs and what's left.
    /// </summary>
    /// <param name="kind">The line's kind.</param>
    public static string UnnamedLine(AllocationLineKind kind)
    {
        if (kind == AllocationLineKind.Bills)
        {
            return "Bills due before next payday";
        }

        return KindName(kind);
    }

    /// <summary>
    /// What's shared out each payday, as a choice.
    /// </summary>
    /// <param name="basis">The basis.</param>
    public static string BasisName(AllocationBasis basis) => basis switch
    {
        AllocationBasis.FixedAmount => "A set amount I move in",
        AllocationBasis.AllMoneyIn => "Everything paid in on payday",
        AllocationBasis.MovedIn => "Money moved in from another account",
        _ => "My pay"
    };

    /// <summary>
    /// Where the money comes from, e.g. <c>Your pay into Current account</c>.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    public static string Source(YourPaydayAllocation allocation)
    {
        ArgumentNullException.ThrowIfNull(allocation);
        string account = AccountName(allocation);

        switch (allocation.Basis)
        {
            case AllocationBasis.FixedAmount:
                return $"{CurrencyFormatter.Format(allocation.FixedAmount ?? 0)} moved into {account} each payday";
            case AllocationBasis.AllMoneyIn:
                return $"Everything paid into {account} on payday";
            case AllocationBasis.MovedIn:
                return $"Money moved into {account} from {FromAccountName(allocation)} this pay period";
            default:
                return $"Your pay into {account}";
        }
    }

    /// <summary>
    /// The account the money arrives in, saying so when it's gone.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    public static string AccountName(YourPaydayAllocation allocation)
    {
        ArgumentNullException.ThrowIfNull(allocation);

        if (allocation.IsAccountMissing || string.IsNullOrEmpty(allocation.AccountName))
        {
            return "an account that's gone";
        }

        return allocation.AccountName;
    }

    /// <summary>
    /// The account the money is moved in from, saying so when it's gone.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    public static string FromAccountName(YourPaydayAllocation allocation)
    {
        ArgumentNullException.ThrowIfNull(allocation);

        if (string.IsNullOrEmpty(allocation.FromAccountName))
        {
            return "an account that's gone";
        }

        return allocation.FromAccountName;
    }

    /// <summary>
    /// The payday and its amount, e.g. <c>Payday 25 November · £2,400.00 to share out</c>, saying when it's still
    /// expected.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    public static string Heading(AllocatedPayday payday)
    {
        ArgumentNullException.ThrowIfNull(payday);
        string day = payday.PayDay.ToString("d MMMM", CultureInfo.CurrentCulture);

        if (payday.IsExpected)
        {
            return $"Payday {day} · {CurrencyFormatter.Format(payday.Amount)} expected";
        }

        return $"Payday {day} · {CurrencyFormatter.Format(payday.Amount)} to share out";
    }

    /// <summary>
    /// Where a line's money goes, e.g. <c>Stays in Current account</c> or <c>To Holiday saver</c>.
    /// </summary>
    /// <param name="destination">Where it goes.</param>
    /// <param name="destinationAccountName">The account it goes to, for
    /// <see cref="AllocationDestination.Account"/>.</param>
    /// <param name="accountName">The account the money arrives in.</param>
    public static string Destination(AllocationDestination destination, string? destinationAccountName,
        string accountName)
    {
        switch (destination)
        {
            case AllocationDestination.Account:
                return $"To {destinationAccountName ?? "an account that's gone"}";
            case AllocationDestination.OffFinTrack:
                return "Off FinTrack";
            default:
                return $"Stays in {accountName}";
        }
    }

    /// <summary>
    /// The asset a line going elsewhere pays into, e.g. <c>Into Pension</c>.
    /// </summary>
    /// <param name="assetName">The asset's name, null when the user can no longer change it.</param>
    public static string IntoAsset(string? assetName) => $"Into {assetName ?? "an asset you can't change"}";

    /// <summary>
    /// How a line's amount is set when it isn't what it asks for, e.g. <c>£200.00</c> or <c>5%</c>, null when it is.
    /// </summary>
    /// <param name="line">The line.</param>
    public static string? AmountSetting(PaydayAllocationLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        switch (line.Amount)
        {
            case AllocationAmount.Fixed:
                return $"{CurrencyFormatter.Format(line.Value ?? 0)} set";
            case AllocationAmount.Percent:
                return $"{(line.Value ?? 0).ToString("0.##", CultureInfo.CurrentCulture)}%";
            default:
                return null;
        }
    }

    /// <summary>
    /// What a line is for that's gone.
    /// </summary>
    /// <param name="kind">The line's kind.</param>
    public static string Missing(AllocationLineKind kind)
    {
        string what = KindName(kind).ToLower(CultureInfo.CurrentCulture);

        return $"This {what} is gone, deleted or no longer shared. Change the line or remove it.";
    }

    /// <summary>
    /// What the lines other than the one taking what's left are given, the money with a job.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    public static decimal Assigned(AllocatedPayday payday)
    {
        ArgumentNullException.ThrowIfNull(payday);

        return payday.Lines.Where(static x => x.Kind != AllocationLineKind.Remainder).Sum(static x => x.Given);
    }

    /// <summary>
    /// The Budgets page's line, e.g. <c>£2,400.00 coming in this payday, £1,742.40 assigned, £657.60 left to
    /// assign</c>.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    public static string LeftToAssign(AllocatedPayday payday)
    {
        ArgumentNullException.ThrowIfNull(payday);
        string comingIn = $"{CurrencyFormatter.Format(payday.Amount)} coming in this payday";

        if (payday.ShortBy > 0)
        {
            return $"{comingIn}, {CurrencyFormatter.Format(payday.ShortBy)} short of what your lines ask.";
        }

        decimal assigned = Assigned(payday);
        decimal left = payday.Amount - assigned;

        if (left <= 0)
        {
            return $"{comingIn}, all of it assigned.";
        }

        return $"{comingIn}, {CurrencyFormatter.Format(assigned)} assigned, " +
               $"{CurrencyFormatter.Format(left)} left to assign.";
    }

    /// <summary>
    /// How far a line has got, e.g. <c>Seen moving on 2 Nov</c>, null while it's waiting or has nothing to move.
    /// </summary>
    /// <param name="line">The line worked out.</param>
    public static string? Progress(AllocatedPaydayLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        string day = string.Empty;

        if (line.DoneOn is { } doneOn)
        {
            day = $" on {doneOn.ToString("d MMM", CultureInfo.CurrentCulture)}";
        }

        return line.Progress switch
        {
            AllocationLineProgress.Seen => $"Seen moving{day}",
            AllocationLineProgress.ByHand => $"Ticked off{day}",
            _ => null
        };
    }

    /// <summary>
    /// Whether a line's money has moved, seen or ticked off.
    /// </summary>
    /// <param name="line">The line worked out.</param>
    public static bool IsDone(AllocatedPaydayLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        return line.Progress is AllocationLineProgress.Seen or AllocationLineProgress.ByHand;
    }

    /// <summary>
    /// How many lines still have money to move, e.g. <c>2 lines to move</c>, or that it's all moved.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    public static string ToMove(AllocatedPayday payday)
    {
        ArgumentNullException.ThrowIfNull(payday);
        int waiting = payday.Lines.Count(static x => x.Progress == AllocationLineProgress.Waiting);

        return waiting switch
        {
            0 => "All moved",
            1 => "1 line to move",
            _ => $"{waiting} lines to move"
        };
    }
}
