namespace FinanceTracker.Contracts.Documents;

/// <summary>
/// What a document is, as the user says, rather than what kind of file it is.
/// </summary>
public enum DocumentKind
{
    /// <summary>
    /// The receipt for what was bought.
    /// </summary>
    Receipt = 1,

    /// <summary>
    /// A warranty, its terms or a claim made under it.
    /// </summary>
    Warranty = 2,

    /// <summary>
    /// Talking to the seller or maker about it, e.g. a support chat or emails.
    /// </summary>
    Support = 3,

    /// <summary>
    /// Anything else to keep with it.
    /// </summary>
    Other = 4
}
