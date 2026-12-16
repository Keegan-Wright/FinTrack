using System.Net;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// Reads an OFX file's elements. OFX 1 is SGML, where a field's closing tag is left out, e.g.
/// <c>&lt;TRNAMT&gt;-12.50</c>, and OFX 2 is XML with every tag closed. Both are read the same way, tag by tag. A
/// field that has a value and isn't closed ends at the next tag. Never through an XML parser, so a file can't bring
/// in entities or a DTD. The header before the first tag and any <c>&lt;?...?&gt;</c> or comment are skipped.
/// </summary>
internal static class OfxTree
{
    /// <summary>
    /// The file's elements, under a root of its own.
    /// </summary>
    /// <param name="text">The file's text.</param>
    public static OfxElement Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        OfxElement root = new("");
        Stack<OfxElement> open = new();
        open.Push(root);
        bool fieldOpen = false;
        int position = text.IndexOf('<', StringComparison.Ordinal);

        while (position >= 0 && position < text.Length)
        {
            int end = text.IndexOf('>', position);

            if (end < 0)
            {
                break;
            }

            string tag = text[(position + 1)..end].Trim();
            int next = text.IndexOf('<', end + 1);
            string between = TextBetween(text, end + 1, next);

            if (tag.StartsWith('?') || tag.StartsWith('!'))
            {
                position = next;
                continue;
            }

            if (tag.StartsWith('/'))
            {
                Close(open, tag[1..].Trim().ToUpperInvariant());
                fieldOpen = false;
                position = next;
                continue;
            }

            // A field left open ends at the next tag
            if (fieldOpen)
            {
                open.Pop();
                fieldOpen = false;
            }

            OfxElement element = new(tag.ToUpperInvariant());
            open.Peek().Children.Add(element);
            open.Push(element);

            if (between.Length > 0)
            {
                element.Value = WebUtility.HtmlDecode(between);
                fieldOpen = true;
            }

            position = next;
        }

        return root;
    }

    /// <summary>
    /// The trimmed text from <paramref name="start"/> to <paramref name="next"/>, or to the end when there's no
    /// next tag.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="start">Just after a tag.</param>
    /// <param name="next">Where the next tag starts, -1 when there's none.</param>
    private static string TextBetween(string text, int start, int next)
    {
        int stop = next;

        if (stop < 0)
        {
            stop = text.Length;
        }

        return text[start..stop].Trim();
    }

    /// <summary>
    /// Closes the open element called <paramref name="name"/> and any left open inside it. A closing tag that
    /// matches nothing open is ignored.
    /// </summary>
    /// <param name="open">The elements open, innermost on top, the root at the bottom.</param>
    /// <param name="name">The tag being closed, in capitals.</param>
    private static void Close(Stack<OfxElement> open, string name)
    {
        if (!open.Any(x => x.Name == name))
        {
            return;
        }

        while (open.Count > 1)
        {
            OfxElement closed = open.Pop();

            if (closed.Name == name)
            {
                return;
            }
        }
    }
}
