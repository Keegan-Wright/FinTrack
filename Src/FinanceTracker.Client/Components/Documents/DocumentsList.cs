using System.Globalization;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Documents;

/// <summary>
/// What the Documents page shows. Transactions still returnable or under warranty first, ending soonest first, then
/// the rest newest first, narrowed to some kinds of document and a search.
/// </summary>
public static class DocumentsList
{
    /// <summary>
    /// Those with a document of one of <paramref name="kinds"/>, every one when there are none, whose description or
    /// a document's name has <paramref name="search"/> in it.
    /// </summary>
    /// <param name="documented">The transactions.</param>
    /// <param name="kinds">The kinds of document, empty for any.</param>
    /// <param name="search">What to look for, null or blank for anything.</param>
    public static List<DocumentedTransaction> Filter(IEnumerable<DocumentedTransaction> documented,
        IReadOnlyCollection<DocumentKind> kinds, string? search)
    {
        ArgumentNullException.ThrowIfNull(kinds);

        IEnumerable<DocumentedTransaction> shown = documented;

        if (kinds.Count > 0)
        {
            shown = shown.Where(x => x.Documents.Any(document => kinds.Contains(document.Kind)));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            shown = shown.Where(x => Mentions(x, term));
        }

        return shown.ToList();
    }

    /// <summary>
    /// Those that can still be returned or are still under warranty on <paramref name="today"/>, the one whose cover
    /// ends soonest first.
    /// </summary>
    /// <param name="documented">The transactions.</param>
    /// <param name="today">The user's today.</param>
    public static List<DocumentedTransaction> StillCovered(IEnumerable<DocumentedTransaction> documented,
        DateOnly today) =>
        documented.Where(x => CoverEnds(x.Transaction, today) is not null)
            .OrderBy(x => CoverEnds(x.Transaction, today))
            .ToList();

    /// <summary>
    /// The rest, newest first.
    /// </summary>
    /// <param name="documented">The transactions.</param>
    /// <param name="today">The user's today.</param>
    public static List<DocumentedTransaction> Others(IEnumerable<DocumentedTransaction> documented, DateOnly today) =>
        documented.Where(x => CoverEnds(x.Transaction, today) is null)
            .OrderByDescending(static x => x.Transaction.TransactionTime)
            .ToList();

    /// <summary>
    /// The soonest of its return and warranty days still to come, null when neither is.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="today">The user's today.</param>
    public static DateOnly? CoverEnds(Transaction transaction, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        DateOnly? soonest = Sooner(null, transaction.ReturnBy, today);

        return Sooner(soonest, transaction.WarrantyUntil, today);
    }

    /// <summary>
    /// <paramref name="day"/> when it's still to come and sooner than <paramref name="soonest"/>, otherwise
    /// <paramref name="soonest"/>.
    /// </summary>
    /// <param name="soonest">The soonest so far, null for none.</param>
    /// <param name="day">The day to weigh up, null for none.</param>
    /// <param name="today">The user's today.</param>
    private static DateOnly? Sooner(DateOnly? soonest, DateOnly? day, DateOnly today)
    {
        if (day is null || day < today)
        {
            return soonest;
        }

        if (soonest is null || day < soonest)
        {
            return day;
        }

        return soonest;
    }

    /// <summary>
    /// The renewals with documents of <paramref name="kinds"/>, all of them when none are chosen, whose name, who
    /// it's with or documents mention <paramref name="search"/>.
    /// </summary>
    /// <param name="documented">The renewals with their documents.</param>
    /// <param name="kinds">The kinds of document to show, none for every kind.</param>
    /// <param name="search">What to look for, nothing for everything.</param>
    public static List<DocumentedRenewal> Filter(IEnumerable<DocumentedRenewal> documented,
        IReadOnlyCollection<DocumentKind> kinds, string? search)
    {
        ArgumentNullException.ThrowIfNull(kinds);

        IEnumerable<DocumentedRenewal> shown = documented;

        if (kinds.Count > 0)
        {
            shown = shown.Where(x => x.Documents.Any(document => kinds.Contains(document.Kind)));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            shown = shown.Where(x => Mentions(x, term));
        }

        return shown.ToList();
    }

    /// <summary>
    /// Whether a renewal's name, who it's with, or its documents' names or text mention <paramref name="term"/>.
    /// </summary>
    /// <param name="documented">The renewal with its documents.</param>
    /// <param name="term">What to look for.</param>
    private static bool Mentions(DocumentedRenewal documented, string term)
    {
        CompareInfo compare = CultureInfo.CurrentCulture.CompareInfo;
        Renewal renewal = documented.Renewal;

        if (compare.IndexOf(renewal.Name, term, CompareOptions.IgnoreCase) >= 0)
        {
            return true;
        }

        if (renewal.Provider is not null && compare.IndexOf(renewal.Provider, term, CompareOptions.IgnoreCase) >= 0)
        {
            return true;
        }

        return MentionedIn(documented.Documents, term);
    }

    /// <summary>
    /// Whether any of <paramref name="documents"/> names or reads <paramref name="term"/>.
    /// </summary>
    /// <param name="documents">The documents.</param>
    /// <param name="term">What to look for.</param>
    private static bool MentionedIn(IEnumerable<Document> documents, string term)
    {
        CompareInfo compare = CultureInfo.CurrentCulture.CompareInfo;

        return documents.Any(x => compare.IndexOf(x.FileName, term, CompareOptions.IgnoreCase) >= 0
                                  || (x.Text is not null
                                      && compare.IndexOf(x.Text, term, CompareOptions.IgnoreCase) >= 0));
    }

    /// <summary>
    /// Whether <paramref name="term"/> is in the transaction's description, or one of its documents' names or the text
    /// read from it.
    /// </summary>
    /// <param name="documented">The transaction.</param>
    /// <param name="term">What to look for.</param>
    private static bool Mentions(DocumentedTransaction documented, string term)
    {
        CompareInfo compare = CultureInfo.CurrentCulture.CompareInfo;

        if (compare.IndexOf(documented.Transaction.Description, term, CompareOptions.IgnoreCase) >= 0)
        {
            return true;
        }

        return MentionedIn(documented.Documents, term);
    }
}
