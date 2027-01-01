using FinanceTracker.Contracts.PaydayAllocations;
using Allocations = FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// Moves a payday allocation's lines between the domain and the API. The contract's enums keep the domain's values.
/// </summary>
internal static class PaydayAllocationMapper
{
    /// <summary>
    /// A line as the domain keeps it. A new line keeps its empty id, for the allocation to give it one.
    /// </summary>
    /// <param name="line">The line from the API.</param>
    public static Allocations.AllocationLine ToDomain(PaydayAllocationLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        return new Allocations.AllocationLine(line.Id, (Allocations.AllocationLineKind)line.Kind, line.TargetId,
            Trimmed(line.Name), (Allocations.AllocationDestination)line.Destination, line.DestinationAccountId,
            (Allocations.AllocationAmount)line.Amount, line.Value, line.FullLimit);
    }

    /// <summary>
    /// A line as the API sends it.
    /// </summary>
    /// <param name="line">The line.</param>
    public static PaydayAllocationLine ToContract(Allocations.AllocationLine line) => new()
    {
        Id = line.Id,
        Kind = (AllocationLineKind)line.Kind,
        TargetId = line.TargetId,
        Name = line.Name,
        Destination = (AllocationDestination)line.Destination,
        DestinationAccountId = line.DestinationAccountId,
        Amount = (AllocationAmount)line.Amount,
        Value = line.Value,
        FullLimit = line.FullLimit
    };

    /// <summary>
    /// A worked out line as the API sends it.
    /// </summary>
    /// <param name="line">The worked out line.</param>
    /// <param name="accountNames">The user's accounts' names, by id.</param>
    /// <param name="month">This payday's record, which says how far the line has got, null for a suggestion.</param>
    public static AllocatedPaydayLine ToContract(Allocations.AllocatedLine line,
        IReadOnlyDictionary<Guid, string> accountNames, Allocations.PaydayAllocationMonth? month)
    {
        string? destinationAccountName = null;

        if (line.Line.DestinationAccountId is { } accountId)
        {
            destinationAccountName = accountNames.GetValueOrDefault(accountId);
        }

        Allocations.AllocationMonthLine? record = month?.Lines.FirstOrDefault(x => x.LineId == line.Line.Id);

        return new AllocatedPaydayLine
        {
            LineId = line.Line.Id,
            Kind = (AllocationLineKind)line.Line.Kind,
            Name = line.Name,
            Destination = (AllocationDestination)line.Line.Destination,
            DestinationAccountName = destinationAccountName,
            Asked = line.Asked,
            Given = line.Given,
            ShortBy = line.ShortBy,
            IsMissing = line.IsMissing,
            AmountThisMonth = record?.AmountThisMonth,
            Progress = Progress(record),
            DoneOn = record?.DoneOn
        };
    }

    /// <summary>
    /// Who pays in as the API sends it.
    /// </summary>
    /// <param name="payer">Who pays in.</param>
    public static PaydayPayer ToContract(Allocations.AllocationPayer payer) => new()
    {
        MemberId = payer.MemberId, AccountId = payer.AccountId, Kept = payer.Kept
    };

    /// <summary>
    /// Who pays in as the domain keeps it.
    /// </summary>
    /// <param name="payer">Who pays in, from the API.</param>
    public static Allocations.AllocationPayer ToDomain(PaydayPayer payer)
    {
        ArgumentNullException.ThrowIfNull(payer);

        return new Allocations.AllocationPayer(payer.MemberId, payer.AccountId, payer.Kept);
    }

    /// <summary>
    /// Someone's share this payday as the API sends it.
    /// </summary>
    /// <param name="share">What they pay in.</param>
    /// <param name="household">The household worked out.</param>
    /// <param name="accounts">The accounts' names and banks, by id.</param>
    public static PaydayPerson ToContract(Allocations.PotShare share, WorkedOutHousehold household,
        IReadOnlyDictionary<Guid, PaydayAccountName> accounts)
    {
        Allocations.AllocationPayer payer = share.Earner.Payer;

        List<PaydayBill> ownBills =
        [
            .. household.Bills.Where(x => x.AccountId == payer.AccountId)
                .OrderBy(static x => x.Due)
                .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(static x => new PaydayBill { Name = x.Name, Due = x.Due, Amount = x.Amount })
        ];

        return new PaydayPerson
        {
            MemberId = payer.MemberId,
            Name = share.Earner.Name,
            IsYou = payer.MemberId == household.You,
            Income = share.Earner.Income,
            IsExpected = share.Earner.IsExpected,
            PaysIn = share.PaysIn,
            Keeps = share.Earner.Income - share.PaysIn,
            OwnBills = ownBills.Sum(static x => x.Amount),
            OwnBillsDue = ownBills,
            PayAccountName = AccountOf(payer.AccountId, accounts)?.Name
        };
    }

    /// <summary>
    /// A transfer as the API sends it, as far along as this payday's record has it.
    /// </summary>
    /// <param name="transfer">The transfer worked out.</param>
    /// <param name="pot">The household's pay shared out.</param>
    /// <param name="accounts">The accounts' names and banks, by id.</param>
    /// <param name="month">This payday's record.</param>
    public static PaydayTransfer ToContract(Allocations.AllocationTransfer transfer, Allocations.HouseholdPot pot,
        IReadOnlyDictionary<Guid, PaydayAccountName> accounts, Allocations.PaydayAllocationMonth? month)
    {
        Allocations.AllocationMonthTransfer? record = month?.Transfers.FirstOrDefault(x => x.Id == transfer.Id);

        List<PaydayTransferPart> parts =
        [
            .. transfer.Parts.Select(part =>
            {
                Allocations.AllocatedLine line = pot.Result.Lines.Single(x => x.Line.Id == part.LineId);

                return new PaydayTransferPart
                {
                    Kind = (AllocationLineKind)line.Line.Kind, Name = line.Name, Amount = part.Amount
                };
            })
        ];

        return new PaydayTransfer
        {
            Id = transfer.Id,
            Kind = (PaydayTransferKind)transfer.Kind,
            PersonName = pot.Shares.FirstOrDefault(x => x.Earner.Payer.MemberId == transfer.Id)?.Earner.Name,
            FromAccountId = transfer.FromAccountId,
            FromAccountName = AccountOf(transfer.FromAccountId, accounts)?.Name,
            ToAccountId = transfer.ToAccountId,
            ToAccountName = AccountOf(transfer.ToAccountId, accounts)?.Name,
            ToBankName = AccountOf(transfer.ToAccountId, accounts)?.BankName,
            Amount = transfer.Amount,
            Moved = record?.Moved ?? 0,
            For = parts,
            Progress = (AllocationLineProgress)(record?.Progress ?? Allocations.AllocationLineProgress.Waiting),
            DoneOn = record?.DoneOn
        };
    }

    /// <summary>
    /// A payday's record as someone else who pays in sees it.
    /// </summary>
    /// <param name="month">The record.</param>
    /// <param name="accounts">The accounts' names and banks, by id.</param>
    /// <param name="viewer">The household member looking.</param>
    public static AllocatedPayday ToShared(Allocations.PaydayAllocationMonth month,
        IReadOnlyDictionary<Guid, PaydayAccountName> accounts, Guid viewer) => new()
    {
        PayDay = month.PayDay,
        NextPayDay = month.NextPayDay,
        Amount = month.Amount,
        IsExpected = month.IsExpected,
        IsDone = month.IsDone,
        Left = month.Amount - month.Lines.Sum(static x => x.Given),
        People =
        [
            .. month.People.Select(x => new PaydayPerson
            {
                MemberId = x.MemberId, Name = x.Name, IsYou = x.MemberId == viewer, Income = x.Income,
                IsExpected = x.IsExpected, PaysIn = x.PaysIn, Keeps = x.Income - x.PaysIn
            })
        ],
        Transfers = [.. month.Transfers.Select(x => ToShared(x, month, accounts))],
        Lines =
        [
            .. month.Lines.Select(x => new AllocatedPaydayLine
            {
                LineId = x.LineId, Kind = (AllocationLineKind)x.Kind, Name = x.Name,
                Destination = (AllocationDestination)x.Destination,
                DestinationAccountName = AccountOf(x.DestinationAccountId, accounts)?.Name,
                Asked = x.Given, Given = x.Given, AmountThisMonth = x.AmountThisMonth,
                Progress = (AllocationLineProgress)x.Progress, DoneOn = x.DoneOn
            })
        ]
    };

    /// <summary>
    /// A recorded transfer as someone else who pays in sees it.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <param name="month">The payday it's in.</param>
    /// <param name="accounts">The accounts' names and banks, by id.</param>
    private static PaydayTransfer ToShared(Allocations.AllocationMonthTransfer transfer,
        Allocations.PaydayAllocationMonth month, IReadOnlyDictionary<Guid, PaydayAccountName> accounts)
    {
        List<PaydayTransferPart> parts = [];

        if (transfer.Kind == Allocations.AllocationTransferKind.OffFinTrack)
        {
            parts.AddRange(month.Lines.Where(x => x.LineId == transfer.Id).Select(static x => new PaydayTransferPart
            {
                Kind = (AllocationLineKind)x.Kind, Name = x.Name, Amount = x.Given
            }));
        }

        return new PaydayTransfer
        {
            Id = transfer.Id,
            Kind = (PaydayTransferKind)transfer.Kind,
            PersonName = month.People.FirstOrDefault(x => x.MemberId == transfer.Id)?.Name,
            FromAccountName = AccountOf(transfer.FromAccountId, accounts)?.Name,
            ToAccountName = AccountOf(transfer.ToAccountId, accounts)?.Name,
            ToBankName = AccountOf(transfer.ToAccountId, accounts)?.BankName,
            Amount = transfer.Amount,
            Moved = transfer.Moved,
            For = parts,
            Progress = (AllocationLineProgress)transfer.Progress,
            DoneOn = transfer.DoneOn
        };
    }

    /// <summary>
    /// What an account is called, null for none or one that's gone.
    /// </summary>
    /// <param name="accountId">The account.</param>
    /// <param name="accounts">The accounts' names and banks, by id.</param>
    private static PaydayAccountName? AccountOf(Guid? accountId,
        IReadOnlyDictionary<Guid, PaydayAccountName> accounts)
    {
        if (accountId is not { } id)
        {
            return null;
        }

        return accounts.GetValueOrDefault(id);
    }

    /// <summary>
    /// <paramref name="name"/> without the spaces around it, null when there's nothing else.
    /// </summary>
    /// <param name="name">A name the user typed.</param>
    private static string? Trimmed(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return name.Trim();
    }

    /// <summary>
    /// How far a line has got as the API sends it, waiting when there's no record of it.
    /// </summary>
    /// <param name="record">The line's record this payday.</param>
    private static AllocationLineProgress Progress(Allocations.AllocationMonthLine? record)
    {
        if (record is null)
        {
            return AllocationLineProgress.Waiting;
        }

        return (AllocationLineProgress)record.Progress;
    }
}
