namespace FinanceTracker.Domain.OpenBanking.Transactions;

/// <summary>
/// One of the bank's <see cref="BankTransaction.ProviderClassifications"/> that's hidden from the user's tags, filters
/// and reports.
/// </summary>
/// <param name="Classification">As the bank sent it.</param>
/// <param name="RuleId">The rule that hid it, null when the user did.</param>
public sealed record HiddenClassification(string Classification, Guid? RuleId)
{
    /// <summary>
    /// Whether the user hid it, which no rule changes.
    /// </summary>
    public bool HiddenByUser => RuleId is null;

    /// <summary>
    /// The bank's <paramref name="classifications"/> less those <paramref name="hidden"/>, casing ignored. A
    /// transaction from before hiding existed has no hidden list at all, read on its own that's null rather than empty.
    /// </summary>
    /// <param name="classifications">The bank's classifications.</param>
    /// <param name="hidden">Those hidden.</param>
    public static IEnumerable<string> Visible(IEnumerable<string> classifications,
        IReadOnlyList<HiddenClassification>? hidden)
    {
        ArgumentNullException.ThrowIfNull(classifications);

        if (hidden is not { Count: > 0 })
        {
            return classifications;
        }

        return classifications.Where(classification => !hidden.Any(x =>
            string.Equals(x.Classification, classification, StringComparison.OrdinalIgnoreCase)));
    }
}
