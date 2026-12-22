using System.Text;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// Whether two descriptions look to be the same transaction's, as a bank's export and its open banking feed often
/// write them differently, e.g. <c>CARD PAYMENT TO TESCO STORES 2041</c> and
/// <c>Tesco</c>.
/// </summary>
internal static class ImportNames
{
    /// <summary>
    /// A word shorter than this isn't enough alone, e.g. <c>CO</c> or <c>LTD</c>.
    /// </summary>
    private const int ShortestWord = 4;

    /// <summary>
    /// Words banks add to describe how money moved rather than who with.
    /// </summary>
    private static readonly HashSet<string> BankWords = new(StringComparer.Ordinal)
    {
        "CARD", "PAYMENT", "PAYMENTS", "PURCHASE", "DIRECT", "DEBIT", "CREDIT", "FASTER", "TRANSFER", "STANDING",
        "ORDER", "BANK", "GIRO", "BILL", "ONLINE", "MOBILE", "FROM", "WITH", "LIMITED", "CONTACTLESS", "REFUND",
        "INTEREST", "CHARGE", "CHARGES", "FEES"
    };

    /// <summary>
    /// Whether either name holds the other, ignoring case, spaces and punctuation, or they share a word that names
    /// who it was with.
    /// </summary>
    /// <param name="first">One description.</param>
    /// <param name="second">The other.</param>
    public static bool AreAlike(string first, string second)
    {
        string firstLetters = LettersAndDigits(first);
        string secondLetters = LettersAndDigits(second);

        if (firstLetters.Length == 0 || secondLetters.Length == 0)
        {
            return false;
        }

        if (firstLetters.Contains(secondLetters, StringComparison.Ordinal) ||
            secondLetters.Contains(firstLetters, StringComparison.Ordinal))
        {
            return true;
        }

        HashSet<string> firstWords = Words(first);

        return Words(second).Overlaps(firstWords);
    }

    /// <summary>
    /// The name's letters and digits in upper case, e.g. <c>COFFEESHOP42</c>.
    /// </summary>
    /// <param name="name">The name.</param>
    private static string LettersAndDigits(string name)
    {
        StringBuilder letters = new(name.Length);

        foreach (char character in name)
        {
            if (char.IsLetterOrDigit(character))
            {
                letters.Append(char.ToUpperInvariant(character));
            }
        }

        return letters.ToString();
    }

    /// <summary>
    /// The name's words that could say who it was with, in upper case. Long enough, not all digits, and not one of
    /// <see cref="BankWords"/>.
    /// </summary>
    /// <param name="name">The name.</param>
    private static HashSet<string> Words(string name)
    {
        HashSet<string> words = new(StringComparer.Ordinal);

        foreach (string word in name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string letters = LettersAndDigits(word);

            if (letters.Length < ShortestWord || letters.All(char.IsDigit) || BankWords.Contains(letters))
            {
                continue;
            }

            words.Add(letters);
        }

        return words;
    }
}
