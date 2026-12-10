using System.ComponentModel;

namespace FinanceTracker.Contracts.Documents;

/// <summary>
/// What a document is.
/// </summary>
public class ChangeDocumentKind
{
    /// <summary>
    /// What it is.
    /// </summary>
    [Description("What the document is, a receipt, warranty, support or other")]
    public DocumentKind Kind { get; init; }
}
