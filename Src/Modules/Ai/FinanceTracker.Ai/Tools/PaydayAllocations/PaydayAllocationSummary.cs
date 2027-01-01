namespace FinanceTracker.Ai.Tools.PaydayAllocations;

/// <summary>
/// The user's payday allocation, worked out for this payday.
/// </summary>
/// <param name="IsSetUp">Whether they've set one up. Without one the rest is empty.</param>
/// <param name="Lines">Each line, the top one first.</param>
/// <param name="Note">How to read it, or that none is set up.</param>
/// <param name="Link">The FinTrack page to check it on.</param>
public sealed record PaydayAllocationSummary(bool IsSetUp, List<PaydayLineFound> Lines, string Note, string Link)
{
    /// <summary>
    /// The ISO 4217 code of the currency the amounts are in, e.g. GBP.
    /// </summary>
    public string? Currency { get; init; } = ToolCurrency.Code;

    /// <summary>
    /// The payday the current pay period started on.
    /// </summary>
    public DateOnly? PayDay { get; init; }

    /// <summary>
    /// The next payday.
    /// </summary>
    public DateOnly? NextPayDay { get; init; }

    /// <summary>
    /// The account the money arrives in.
    /// </summary>
    public string? Account { get; init; }

    /// <summary>
    /// What's shared out, e.g. Their pay or Money moved in from Current account.
    /// </summary>
    public string? SharedOut { get; init; }

    /// <summary>
    /// How much is shared out this payday.
    /// </summary>
    public decimal? Amount { get; init; }

    /// <summary>
    /// Whether the amount is only expected, as the money hasn't arrived yet.
    /// </summary>
    public bool? AmountIsExpected { get; init; }

    /// <summary>
    /// What no line took, left to assign.
    /// </summary>
    public decimal? Left { get; init; }

    /// <summary>
    /// How much more the lines ask than there is, null when there's enough.
    /// </summary>
    public decimal? ShortBy { get; init; }

    /// <summary>
    /// Whether every line is done for this payday.
    /// </summary>
    public bool? IsDone { get; init; }

    /// <summary>
    /// What each person pays into the shared account, null unless it's the household's pay.
    /// </summary>
    public List<string>? PayingIn { get; init; }

    /// <summary>
    /// The transfers still to make, null unless it's the household's pay.
    /// </summary>
    public List<string>? TransfersToMake { get; init; }
}
