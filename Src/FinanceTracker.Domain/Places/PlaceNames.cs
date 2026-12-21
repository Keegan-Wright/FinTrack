using System.Globalization;
using System.Text;

namespace FinanceTracker.Domain.Places;

/// <summary>
/// Where a payment was made, worked out from the bank's description, so each visit to the same shop groups together.
/// The bank's wording around the shop's name is taken off. That's how it was paid, dates, card numbers, references and
/// the country. The user can rename or merge what's left, see <see cref="PlaceRename"/>.
/// </summary>
public static class PlaceNames
{
    /// <summary>
    /// Payment services that put their own name before the shop's, e.g. <c>SQ *CORNER CAFE</c>.
    /// </summary>
    private static readonly HashSet<string> Processors = new(StringComparer.OrdinalIgnoreCase)
    {
        "SQ", "SUMUP", "SUM UP", "IZ", "IZETTLE", "ZETTLE", "ZTL", "PAYPAL", "PP", "SP", "TST", "CRV", "GOOGLE"
    };

    /// <summary>
    /// How it was paid, as banks put it before the shop's name. Longest first, so <c>CARD PAYMENT TO</c> goes whole.
    /// </summary>
    private static readonly string[][] PaymentWords =
    [
        ["DEBIT", "CARD", "PAYMENT", "TO"], ["CARD", "PAYMENT", "TO"], ["BILL", "PAYMENT", "TO"],
        ["CONTACTLESS", "PAYMENT"], ["FASTER", "PAYMENT"], ["DEBIT", "CARD", "PAYMENT"], ["CARD", "PAYMENT"],
        ["CARD", "PURCHASE"], ["PAYMENT", "TO"], ["CONTACTLESS"], ["POS"], ["VIS"], ["CD"], ["DD"], ["SO"], ["BGC"],
        ["FPO"], ["TFR"]
    ];

    /// <summary>
    /// What banks put after the shop's name that isn't part of it, a country, currency or phone wallet.
    /// </summary>
    private static readonly string[][] TrailingWords =
    [
        ["VIA", "APPLE", "PAY"], ["VIA", "GOOGLE", "PAY"], ["APPLE", "PAY"], ["GOOGLE", "PAY"], ["GB"], ["GBR"],
        ["UK"], ["GBP"], ["IE"], ["IRL"], ["EUR"]
    ];

    /// <summary>
    /// Words that start a reference, which runs to the end.
    /// </summary>
    private static readonly HashSet<string> ReferenceWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "REF", "REF:", "REF.", "REFERENCE", "REFERENCE:"
    };

    /// <summary>
    /// Month names, which go with the date they're part of, e.g. <c>ON 05 DEC</c>.
    /// </summary>
    private static readonly HashSet<string> MonthWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "SEPT", "OCT", "NOV", "DEC", "JANUARY",
        "FEBRUARY", "MARCH", "APRIL", "JUNE", "JULY", "AUGUST", "SEPTEMBER", "OCTOBER", "NOVEMBER", "DECEMBER"
    };

    /// <summary>
    /// The place a transaction with <paramref name="description"/> was at, e.g. <c>Corner Shop</c> from
    /// <c>CARD PAYMENT TO CORNER SHOP ON 05 DEC</c>. In title case when the bank wrote it all in capitals. When nothing
    /// is left after the tidying, the description with only its digits taken out, or as it is.
    /// </summary>
    /// <param name="description">The bank's description.</param>
    public static string Name(string description)
    {
        ArgumentNullException.ThrowIfNull(description);

        List<string> words = Words(AfterProcessor(description));
        words = WithoutLeading(words, PaymentWords);
        words = BeforeReference(words);
        words = WithoutDates(words);
        words = words.Where(IsNameWord).ToList();
        words = WithoutTrailing(words, TrailingWords);

        string name = Tidy(words);

        if (name.Length == 0)
        {
            name = Tidy(Words(description).Select(WithoutDigits).Where(static x => x.Any(char.IsLetter)).ToList());
        }

        if (name.Length == 0)
        {
            name = description.Trim();
        }

        return InTitleCase(name);
    }

    /// <summary>
    /// What two names have to share to be the same place, their letters and digits in upper case. So <c>Corner
    /// shop</c> and <c>CORNER SHOP</c> are one place.
    /// </summary>
    /// <param name="name">The place's name.</param>
    public static string Key(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        StringBuilder builder = new(name.Length);

        foreach (char character in name)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToUpperInvariant(character));
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// The text without a payment service's name before a <c>*</c>, e.g. <c>CORNER CAFE</c> from
    /// <c>SQ *CORNER CAFE</c>, keeping what came before the service's name. Anything else with a <c>*</c> keeps what's
    /// before it, as that's the shop and what's after is an order number, e.g. <c>AMAZON.CO.UK</c> from
    /// <c>AMAZON.CO.UK*AB1CD2EF</c>.
    /// </summary>
    /// <param name="description">The bank's description.</param>
    private static string AfterProcessor(string description)
    {
        int star = description.IndexOf('*', StringComparison.Ordinal);

        if (star < 0)
        {
            return description;
        }

        string before = description[..star].Trim(' ', '_', '-');
        string after = description[(star + 1)..].Trim(' ', '_', '-');

        if (!before.Any(char.IsLetter))
        {
            return AfterProcessor(after);
        }

        if (WithoutProcessor(Words(before)) is { } rest)
        {
            return string.Join(' ', [.. rest, AfterProcessor(after)]);
        }

        return before;
    }

    /// <summary>
    /// The words before a payment service's name at their end, null when they don't end in one.
    /// </summary>
    /// <param name="words">The words before a <c>*</c>.</param>
    private static List<string>? WithoutProcessor(List<string> words)
    {
        if (words.Count >= 2 && Processors.Contains($"{words[^2]} {words[^1]}"))
        {
            return words[..^2];
        }

        if (Processors.Contains(words[^1]))
        {
            return words[..^1];
        }

        return null;
    }

    /// <summary>
    /// The words in <paramref name="text"/>, split on spaces.
    /// </summary>
    /// <param name="text">The text.</param>
    private static List<string> Words(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>
    /// The words without any of <paramref name="phrases"/> at the start, as many times as they're there. Left as they
    /// are when nothing would be left.
    /// </summary>
    /// <param name="words">The words.</param>
    /// <param name="phrases">The phrases to take off.</param>
    private static List<string> WithoutLeading(List<string> words, string[][] phrases)
    {
        List<string> left = words;
        bool tookOne = true;

        while (tookOne)
        {
            tookOne = false;

            foreach (string[] phrase in phrases)
            {
                if (left.Count > phrase.Length && StartsWith(left, phrase, 0))
                {
                    left = left[phrase.Length..];
                    tookOne = true;
                    break;
                }
            }
        }

        return left;
    }

    /// <summary>
    /// The words without any of <paramref name="phrases"/> at the end, as many times as they're there. Left as they
    /// are when nothing would be left.
    /// </summary>
    /// <param name="words">The words.</param>
    /// <param name="phrases">The phrases to take off.</param>
    private static List<string> WithoutTrailing(List<string> words, string[][] phrases)
    {
        List<string> left = words;
        bool tookOne = true;

        while (tookOne)
        {
            tookOne = false;

            foreach (string[] phrase in phrases)
            {
                if (left.Count > phrase.Length && StartsWith(left, phrase, left.Count - phrase.Length))
                {
                    left = left[..^phrase.Length];
                    tookOne = true;
                    break;
                }
            }
        }

        return left;
    }

    /// <summary>
    /// Whether <paramref name="words"/> has <paramref name="phrase"/> from <paramref name="start"/>, in any case.
    /// </summary>
    /// <param name="words">The words.</param>
    /// <param name="phrase">The phrase.</param>
    /// <param name="start">Where in the words to look.</param>
    private static bool StartsWith(List<string> words, string[] phrase, int start)
    {
        for (int index = 0; index < phrase.Length; index++)
        {
            if (!string.Equals(words[start + index], phrase[index], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The words before a reference, e.g. <c>ACME LTD</c> from <c>ACME LTD REF INVOICE</c>. All of them when the
    /// reference is first.
    /// </summary>
    /// <param name="words">The words.</param>
    private static List<string> BeforeReference(List<string> words)
    {
        int reference = words.FindIndex(ReferenceWords.Contains);

        if (reference <= 0)
        {
            return words;
        }

        return words[..reference];
    }

    /// <summary>
    /// The words without the month names in a date, e.g. <c>DEC</c> in <c>05 DEC</c>, and the <c>ON</c> before one.
    /// A month name on its own stays, it may be part of a shop's name.
    /// </summary>
    /// <param name="words">The words.</param>
    private static List<string> WithoutDates(List<string> words)
    {
        bool[] inDate = new bool[words.Count];

        for (int index = 0; index < words.Count; index++)
        {
            if (MonthWords.Contains(words[index]) && (HasDigit(words, index - 1) || HasDigit(words, index + 1)))
            {
                inDate[index] = true;
            }
        }

        List<string> left = [];

        for (int index = 0; index < words.Count; index++)
        {
            if (inDate[index])
            {
                continue;
            }

            bool startsADate = index + 1 < words.Count && (inDate[index + 1] || HasDigit(words, index + 1));

            if (string.Equals(words[index], "ON", StringComparison.OrdinalIgnoreCase) && startsADate)
            {
                continue;
            }

            left.Add(words[index]);
        }

        return left;
    }

    /// <summary>
    /// Whether the word at <paramref name="index"/> is there and has a digit in.
    /// </summary>
    /// <param name="words">The words.</param>
    /// <param name="index">Which word.</param>
    private static bool HasDigit(List<string> words, int index) =>
        index >= 0 && index < words.Count && words[index].Any(char.IsDigit);

    /// <summary>
    /// Whether a word is part of a name. Words with a digit in are dropped, as they're a date, time, card number,
    /// store number or reference that changes each time. So are words with no letters, e.g. <c>****</c>, but not
    /// <c>&amp;</c>.
    /// </summary>
    /// <param name="word">The word.</param>
    private static bool IsNameWord(string word)
    {
        if (word.Any(char.IsDigit))
        {
            return false;
        }

        return word == "&" || word.Any(char.IsLetter);
    }

    /// <summary>
    /// The word with its digits taken out.
    /// </summary>
    /// <param name="word">The word.</param>
    private static string WithoutDigits(string word)
    {
        StringBuilder builder = new(word.Length);

        foreach (char character in word)
        {
            if (!char.IsDigit(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// The words joined with spaces, without the punctuation banks leave at either end.
    /// </summary>
    /// <param name="words">The words.</param>
    private static string Tidy(List<string> words) =>
        string.Join(' ', words).Trim(' ', '-', '*', '#', '/', '.', ',', ':', '_', '&');

    /// <summary>
    /// The name in title case when it's all in capitals, e.g. <c>Corner Shop</c> for <c>CORNER SHOP</c>. A name with
    /// any small letters is kept as the bank wrote it.
    /// </summary>
    /// <param name="name">The name.</param>
    private static string InTitleCase(string name)
    {
        if (name.Any(char.IsLower))
        {
            return name;
        }

        TextInfo text = CultureInfo.CurrentCulture.TextInfo;

        return text.ToTitleCase(name.ToLower(CultureInfo.CurrentCulture));
    }
}
