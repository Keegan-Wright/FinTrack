using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// Finds which rows of an import file are already in the account. A row whose id an earlier import kept is in, and
/// otherwise one with the same amount at most <see cref="MaxDaysApart"/> days away, the same when their names are
/// alike and possibly when they aren't. Each transaction is one row's at most, names alike winning, then the nearest
/// day, then the earliest row.
/// </summary>
internal static class ImportMatcher
{
    /// <summary>
    /// How many days apart a row and a transaction can be, as a card payment can be dated the day it was made in one
    /// and the day it cleared in the other.
    /// </summary>
    public const int MaxDaysApart = 3;

    /// <summary>
    /// How many more rows have to match turned round before they look the wrong way round, so a few that happen to
    /// match aren't enough.
    /// </summary>
    private const int FewestTurnedMatches = 3;

    /// <summary>
    /// How many rows a card's file has to have before most being money in says they're the wrong way round.
    /// </summary>
    private const int FewestCardRows = 5;

    /// <summary>
    /// The transaction each row looks to be, in the rows' order, null for a row that looks new.
    /// </summary>
    /// <param name="rows">The file's rows.</param>
    /// <param name="rowIds">Their ids, see <see cref="ImportRowIds"/>.</param>
    /// <param name="existing">The account's transactions around the file's days.</param>
    /// <param name="turnedRound">Whether to match the rows' amounts the other way round.</param>
    public static List<ImportMatch?> Match(IReadOnlyList<ImportRow> rows, IReadOnlyList<string> rowIds,
        IReadOnlyList<ExistingTransaction> existing, bool turnedRound = false)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(rowIds);
        ArgumentNullException.ThrowIfNull(existing);

        List<ImportMatch?> matches = Enumerable.Repeat<ImportMatch?>(null, rows.Count).ToList();
        HashSet<Guid> claimed = [];

        if (!turnedRound)
        {
            MatchImportedBefore(rowIds, existing, matches, claimed);
        }

        List<ImportMatchCandidate> candidates = Candidates(rows, existing, matches, turnedRound)
            .OrderBy(static x => x.Kind)
            .ThenBy(static x => x.DaysApart)
            .ThenBy(static x => x.Row)
            .ToList();

        foreach (ImportMatchCandidate candidate in candidates)
        {
            if (matches[candidate.Row] is not null || claimed.Contains(candidate.Transaction.Id))
            {
                continue;
            }

            matches[candidate.Row] = ToMatch(candidate.Kind, candidate.Transaction);
            claimed.Add(candidate.Transaction.Id);
        }

        return matches;
    }

    /// <summary>
    /// Whether the rows' money in and out look the wrong way round. When more of them match turned round than as
    /// they are, or with nothing matching either way, when the account is a card and most of the rows are money in,
    /// as a card's are mostly spending.
    /// </summary>
    /// <param name="rows">The file's rows.</param>
    /// <param name="rowIds">Their ids.</param>
    /// <param name="existing">The account's transactions around the file's days.</param>
    /// <param name="matches">What the rows matched as they are.</param>
    /// <param name="isCard">Whether the account is a card.</param>
    public static bool LooksReversed(IReadOnlyList<ImportRow> rows, IReadOnlyList<string> rowIds,
        IReadOnlyList<ExistingTransaction> existing, IReadOnlyList<ImportMatch?> matches, bool isCard)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(matches);

        int asTheyAre = matches.Count(static x => x is not null);
        int turned = Match(rows, rowIds, existing, turnedRound: true).Count(static x => x is not null);

        if (turned > asTheyAre && turned >= FewestTurnedMatches)
        {
            return true;
        }

        if (asTheyAre > 0 || !isCard || rows.Count < FewestCardRows)
        {
            return false;
        }

        int moneyIn = rows.Count(static x => x.Amount > 0);

        return moneyIn * 3 > rows.Count * 2;
    }

    /// <summary>
    /// Matches the rows whose ids an earlier import kept.
    /// </summary>
    /// <param name="rowIds">The rows' ids.</param>
    /// <param name="existing">The account's transactions.</param>
    /// <param name="matches">Each row's match, those found set.</param>
    /// <param name="claimed">The transactions matched, those found added.</param>
    private static void MatchImportedBefore(IReadOnlyList<string> rowIds, IReadOnlyList<ExistingTransaction> existing,
        List<ImportMatch?> matches, HashSet<Guid> claimed)
    {
        Dictionary<string, ExistingTransaction> imported = new(StringComparer.Ordinal);

        foreach (ExistingTransaction transaction in existing)
        {
            if (transaction.ExternalId.StartsWith(ImportRowIds.Prefix, StringComparison.Ordinal))
            {
                imported.TryAdd(transaction.ExternalId, transaction);
            }
        }

        for (int row = 0; row < rowIds.Count; row++)
        {
            if (imported.TryGetValue(rowIds[row], out ExistingTransaction? transaction))
            {
                matches[row] = ToMatch(ImportMatchKind.ImportedBefore, transaction);
                claimed.Add(transaction.Id);
            }
        }
    }

    /// <summary>
    /// Every transaction each row not yet matched could be, by amount and day.
    /// </summary>
    /// <param name="rows">The file's rows.</param>
    /// <param name="existing">The account's transactions.</param>
    /// <param name="matches">Each row's match so far.</param>
    /// <param name="turnedRound">Whether to match the rows' amounts the other way round.</param>
    private static IEnumerable<ImportMatchCandidate> Candidates(IReadOnlyList<ImportRow> rows,
        IReadOnlyList<ExistingTransaction> existing, List<ImportMatch?> matches, bool turnedRound)
    {
        ILookup<decimal, ExistingTransaction> byAmount = existing.ToLookup(static x => x.Amount);

        for (int row = 0; row < rows.Count; row++)
        {
            if (matches[row] is not null)
            {
                continue;
            }

            ImportRow importRow = rows[row];
            decimal amount = turnedRound ? -importRow.Amount : importRow.Amount;

            foreach (ExistingTransaction transaction in byAmount[amount])
            {
                int daysApart = Math.Abs(importRow.Date.DayNumber - transaction.Date.DayNumber);

                if (daysApart > MaxDaysApart)
                {
                    continue;
                }

                ImportMatchKind kind = ImportMatchKind.Possible;

                if (AreAlike(importRow, transaction))
                {
                    kind = ImportMatchKind.Same;
                }

                yield return new ImportMatchCandidate(row, transaction, kind, daysApart);
            }
        }
    }

    /// <summary>
    /// Whether the row's description is like the transaction's, or like the merchant or counterparty its bank named.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="transaction">The transaction.</param>
    private static bool AreAlike(ImportRow row, ExistingTransaction transaction)
    {
        if (ImportNames.AreAlike(row.Description, transaction.Description))
        {
            return true;
        }

        return transaction.OtherNames.Any(x => ImportNames.AreAlike(row.Description, x));
    }

    /// <summary>
    /// The match with <paramref name="transaction"/>.
    /// </summary>
    /// <param name="kind">How sure it is.</param>
    /// <param name="transaction">The transaction.</param>
    private static ImportMatch ToMatch(ImportMatchKind kind, ExistingTransaction transaction) => new()
    {
        Kind = kind,
        TransactionId = transaction.Id,
        Date = transaction.Date,
        Description = transaction.Description
    };
}
