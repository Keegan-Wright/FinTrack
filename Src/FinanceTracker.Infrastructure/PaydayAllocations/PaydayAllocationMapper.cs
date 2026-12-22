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
