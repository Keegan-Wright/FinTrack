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
        AllocationBasis.HouseholdPay => "My household's pay",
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
            case AllocationBasis.HouseholdPay:
                string then = string.Empty;

                if (allocation.RestAccountId is not null)
                {
                    then = $" then on to {LinesAccountName(allocation)}";
                }

                return $"Your household's pay into {account}{then}, {SharingSummary(allocation.Sharing)}";
            default:
                return $"Your pay into {account}";
        }
    }

    /// <summary>
    /// How a household shares its costs, as a choice.
    /// </summary>
    /// <param name="sharing">How it's shared.</param>
    public static string SharingName(PotSharing sharing) => sharing switch
    {
        PotSharing.ByIncome => "By what each person is paid",
        PotSharing.Evenly => "Evenly",
        _ => "Each person keeps an amount and pays in the rest"
    };

    /// <summary>
    /// How a household shares its costs, at the end of a sentence.
    /// </summary>
    /// <param name="sharing">How it's shared.</param>
    private static string SharingSummary(PotSharing? sharing) => sharing switch
    {
        PotSharing.ByIncome => "split by what each person is paid",
        PotSharing.Evenly => "split evenly",
        _ => "each keeping some back"
    };

    /// <summary>
    /// Someone who pays in, saying when it's the user, e.g. <c>Alex Example (you)</c>.
    /// </summary>
    /// <param name="name">Their name.</param>
    /// <param name="isYou">Whether it's the user.</param>
    public static string PersonName(string name, bool isYou)
    {
        if (isYou)
        {
            return $"{name} (you)";
        }

        return name;
    }

    /// <summary>
    /// What someone is paid and keeps, e.g. <c>Paid £3,000.00, keeps £550.00</c>.
    /// </summary>
    /// <param name="person">Who.</param>
    public static string PaidAndKeeps(PaydayPerson person)
    {
        ArgumentNullException.ThrowIfNull(person);
        string paid = person.IsExpected ? "Expecting" : "Paid";

        return $"{paid} {CurrencyFormatter.Format(person.Income)}, keeps {CurrencyFormatter.Format(person.Keeps)}";
    }

    /// <summary>
    /// The bills due from someone's own account, which what they keep has to cover, null for none.
    /// </summary>
    /// <param name="person">Who.</param>
    public static string? OwnBills(PaydayPerson person)
    {
        ArgumentNullException.ThrowIfNull(person);

        if (person.OwnBills <= 0)
        {
            return null;
        }

        string account = person.PayAccountName ?? "their own account";
        string bills = $"{CurrencyFormatter.Format(person.OwnBills)} of bills due from {account}";

        if (person.OwnBills > person.Keeps)
        {
            return $"{bills}, {CurrencyFormatter.Format(person.OwnBills - person.Keeps)} more than they keep";
        }

        return bills;
    }

    /// <summary>
    /// How many bills there are, e.g. <c>1 bill</c> or <c>4 bills</c>.
    /// </summary>
    /// <param name="count">How many.</param>
    public static string BillCount(int count)
    {
        if (count == 1)
        {
            return "1 bill";
        }

        return $"{count} bills";
    }

    /// <summary>
    /// Where a transfer goes, or who's paying in.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    public static string TransferName(PaydayTransfer transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        switch (transfer.Kind)
        {
            case PaydayTransferKind.PayIn:
                return $"{transfer.PersonName} pays in";
            case PaydayTransferKind.ToAccount:
            case PaydayTransferKind.MoveOn:
                return transfer.ToAccountName ?? "An account that's gone";
            default:
                return transfer.For.Count == 0 ? "Off FinTrack" : PartName(transfer.For[0]);
        }
    }

    /// <summary>
    /// What a transfer is for, or the account someone pays in from, e.g. <c>Food £350.00, Holiday £150.00</c>. Null when
    /// its name already says.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    public static string? TransferDetails(PaydayTransfer transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        if (transfer.Kind == PaydayTransferKind.PayIn)
        {
            return $"From {transfer.FromAccountName ?? "an account FinTrack doesn't see"}";
        }

        if (transfer.Kind == PaydayTransferKind.MoveOn)
        {
            return $"Everything {transfer.FromAccountName ?? "the shared account"} doesn't keep";
        }

        if (transfer.Kind == PaydayTransferKind.OffFinTrack || transfer.For.Count == 0)
        {
            return null;
        }

        if (transfer.For.Count == 1)
        {
            return PartName(transfer.For[0]);
        }

        return string.Join(", ",
            transfer.For.Select(static x => $"{PartName(x)} {CurrencyFormatter.Format(x.Amount)}"));
    }

    /// <summary>
    /// How far a transfer has got, e.g. <c>Seen moving on 2 Nov</c> or <c>£200.00 moved so far</c>, null while none of
    /// it has.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    public static string? TransferProgress(PaydayTransfer transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        if (transfer.Progress == AllocationLineProgress.Waiting && transfer.Moved > 0)
        {
            return $"{CurrencyFormatter.Format(transfer.Moved)} moved so far";
        }

        return Progress(transfer.Progress, transfer.DoneOn);
    }

    /// <summary>
    /// What some of a transfer is for.
    /// </summary>
    /// <param name="part">The part.</param>
    private static string PartName(PaydayTransferPart part) => part.Name ?? UnnamedLine(part.Kind);

    /// <summary>
    /// What stays in the shared account once every transfer out of it is made.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    public static decimal StaysInSharedAccount(AllocatedPayday payday)
    {
        ArgumentNullException.ThrowIfNull(payday);

        if (payday.Transfers.Find(static x => x.Kind == PaydayTransferKind.MoveOn) is { } movesOn)
        {
            return payday.Amount - movesOn.Amount;
        }

        return payday.Amount - PaidToLines(payday);
    }

    /// <summary>
    /// What stays in the account the rest moves on to once every transfer out of it is made, 0 when nothing moves on.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    public static decimal StaysInRestAccount(AllocatedPayday payday)
    {
        ArgumentNullException.ThrowIfNull(payday);

        if (payday.Transfers.Find(static x => x.Kind == PaydayTransferKind.MoveOn) is not { } movesOn)
        {
            return 0;
        }

        return movesOn.Amount - PaidToLines(payday);
    }

    /// <summary>
    /// What the transfers that pay the lines come to, leaving out those that bring the money together first.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    private static decimal PaidToLines(AllocatedPayday payday) => payday.Transfers
        .Where(static x => x.Kind is PaydayTransferKind.ToAccount or PaydayTransferKind.OffFinTrack)
        .Sum(static x => x.Amount);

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
    /// The account the lines are paid from, saying so when it's gone. That's the one the rest moves on to when there is
    /// one, otherwise the one the money arrives in.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    public static string LinesAccountName(YourPaydayAllocation allocation)
    {
        ArgumentNullException.ThrowIfNull(allocation);

        if (allocation.RestAccountId is null)
        {
            return AccountName(allocation);
        }

        if (string.IsNullOrEmpty(allocation.RestAccountName))
        {
            return "an account that's gone";
        }

        return allocation.RestAccountName;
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

        if (payday.People.Count > 0)
        {
            comingIn = $"{CurrencyFormatter.Format(payday.Amount)} paid in by your household this payday";
        }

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

        return Progress(line.Progress, line.DoneOn);
    }

    /// <summary>
    /// How far a line or transfer has got, null while it's waiting or has nothing to move.
    /// </summary>
    /// <param name="progress">How far.</param>
    /// <param name="doneOn">The day it was done, null when it isn't.</param>
    private static string? Progress(AllocationLineProgress progress, DateOnly? doneOn)
    {
        string day = string.Empty;

        if (doneOn is { } on)
        {
            day = $" on {on.ToString("d MMM", CultureInfo.CurrentCulture)}";
        }

        return progress switch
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
    /// How many of a household's transfers are still to make, or that they're all made.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    private static string TransfersToMake(AllocatedPayday payday)
    {
        int waiting = payday.Transfers.Count(static x => x.Progress == AllocationLineProgress.Waiting);

        return waiting switch
        {
            0 => "All moved",
            1 => "1 transfer to make",
            _ => $"{waiting} transfers to make"
        };
    }

    /// <summary>
    /// How many lines still have money to move, e.g. <c>2 lines to move</c>, or that it's all moved.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    public static string ToMove(AllocatedPayday payday)
    {
        ArgumentNullException.ThrowIfNull(payday);

        if (payday.Transfers.Count > 0)
        {
            return TransfersToMake(payday);
        }

        int waiting = payday.Lines.Count(static x => x.Progress == AllocationLineProgress.Waiting);

        return waiting switch
        {
            0 => "All moved",
            1 => "1 line to move",
            _ => $"{waiting} lines to move"
        };
    }
}
