using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace FinanceTracker.Ai.Receipts;

/// <summary>
/// Takes the text out of a PDF, as an emailed or downloaded receipt has it, without a model. A scanned one is only
/// pictures, so it has none.
/// </summary>
internal static class PdfText
{
    /// <summary>
    /// The most pages read, a receipt is rarely more than one or two.
    /// </summary>
    public const int MaxPages = 10;

    /// <summary>
    /// The text of <paramref name="content"/>'s first pages in the order it's laid out, null when it has none or
    /// can't be opened, e.g. it has a password.
    /// </summary>
    /// <param name="content">The PDF.</param>
    public static string? Of(byte[] content)
    {
        try
        {
            using PdfDocument document = PdfDocument.Open(content);
            StringBuilder text = new();

            foreach (Page page in document.GetPages().Take(MaxPages))
            {
                text.AppendLine(ContentOrderTextExtractor.GetText(page));
            }

            string read = text.ToString().Trim();

            return read.Length == 0 ? null : read;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // PdfPig throws its own kinds for broken, encrypted or odd files, none of which has text to give
            return null;
        }
    }
}
