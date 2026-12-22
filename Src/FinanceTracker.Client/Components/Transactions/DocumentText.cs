using System.Globalization;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// How the documents kept with a transaction read on screen.
/// </summary>
public static class DocumentText
{
    /// <summary>
    /// What a file picker offers. Photos, the iPhone's HEIC ones included, and PDFs.
    /// </summary>
    public const string Accept = "image/*,.heic,.heif,application/pdf";

    /// <summary>
    /// Whether the documents can be opened. Once the bank has settled it, for whoever can change it, or when it has
    /// some to look at.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static bool Offered(Transaction transaction)
    {
        if (transaction.DocumentKinds.Count > 0)
        {
            return true;
        }

        return !transaction.Pending && !transaction.IsReadOnly;
    }

    /// <summary>
    /// <c>Add a document</c> when there's none, <c>Documents (2)</c> when there are.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static string ActionLabel(Transaction transaction)
    {
        if (transaction.DocumentKinds.Count == 0)
        {
            return "Add a document";
        }

        return $"Documents ({transaction.DocumentKinds.Count})";
    }

    /// <summary>
    /// What a transaction's documents are, each kind once, e.g. <c>Receipt, warranty</c>, for its chip.
    /// </summary>
    /// <param name="kinds">What each document is, at least one.</param>
    public static string Chip(IEnumerable<DocumentKind> kinds)
    {
        List<string> labels = kinds.Distinct().Order().Select(Label).ToList();
        string first = labels[0];
        List<string> rest = labels.Skip(1).Select(static x => x.ToLower(CultureInfo.CurrentCulture)).ToList();

        return string.Join(", ", [first, .. rest]);
    }

    /// <summary>
    /// e.g. <c>3 documents kept with it</c>, the chip's tooltip.
    /// </summary>
    /// <param name="count">How many it has, at least one.</param>
    public static string ChipTitle(int count)
    {
        if (count == 1)
        {
            return "1 document kept with it, open it from the transaction's menu";
        }

        return $"{count} documents kept with it, open them from the transaction's menu";
    }

    /// <summary>
    /// What a kind of document is called, e.g. <c>Warranty</c>.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string Label(DocumentKind kind) => kind switch
    {
        DocumentKind.Receipt => "Receipt",
        DocumentKind.Warranty => "Warranty",
        DocumentKind.Support => "Support",
        _ => "Other"
    };

    /// <summary>
    /// The menu item saying what a document is, e.g. <c>Mark as warranty</c>.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string MarkAs(DocumentKind kind) =>
        $"Mark as {Label(kind).ToLower(CultureInfo.CurrentCulture)}";

    /// <summary>
    /// The icon for a kind of document.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string KindIcon(DocumentKind kind) => kind switch
    {
        DocumentKind.Receipt => MudBlazor.Icons.Material.Outlined.Receipt,
        DocumentKind.Warranty => MudBlazor.Icons.Material.Outlined.VerifiedUser,
        DocumentKind.Support => MudBlazor.Icons.Material.Outlined.SupportAgent,
        _ => MudBlazor.Icons.Material.Outlined.Description
    };

    /// <summary>
    /// e.g. <c>Receipt, 1.2 MB, added 3 Dec 2026</c>, or <c>… by Alex Example</c> when someone else added it.
    /// </summary>
    /// <param name="document">The document.</param>
    public static string Details(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);

        string added = document.AddedAt.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture);
        string details = $"{Label(document.Kind)}, {Size(document.Size)}, added {added}";

        if (document.AddedBy is { } addedBy)
        {
            return $"{details} by {addedBy}";
        }

        return details;
    }

    /// <summary>
    /// A file's size, e.g. <c>820 KB</c> or <c>1.2 MB</c>.
    /// </summary>
    /// <param name="bytes">Its size in bytes.</param>
    public static string Size(long bytes)
    {
        const double kilobyte = 1024;
        const double megabyte = kilobyte * 1024;

        if (bytes >= megabyte)
        {
            return (bytes / megabyte).ToString("0.#", CultureInfo.CurrentCulture) + " MB";
        }

        double kilobytes = Math.Max(1, Math.Round(bytes / kilobyte));

        return kilobytes.ToString("0", CultureInfo.CurrentCulture) + " KB";
    }

    /// <summary>
    /// Whether the browser can show the document as an image. HEIC only shows in Safari, so it's a download like a PDF.
    /// </summary>
    /// <param name="document">The document.</param>
    public static bool Previewable(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return document.ContentType is "image/jpeg" or "image/png" or "image/webp";
    }

    /// <summary>
    /// The icon for a document with no preview, a PDF's or a photo's.
    /// </summary>
    /// <param name="document">The document.</param>
    public static string Icon(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.ContentType == "application/pdf")
        {
            return MudBlazor.Icons.Material.Outlined.PictureAsPdf;
        }

        return MudBlazor.Icons.Material.Outlined.Image;
    }
}
