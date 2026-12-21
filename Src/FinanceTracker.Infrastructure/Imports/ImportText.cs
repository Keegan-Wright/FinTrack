using System.Text;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// An import file's bytes as text. A byte order mark says what it is. Without one it's UTF-8, unless the bytes can't
/// be, when it's Windows-1252, as many UK banks' exports are, e.g. a <c>£</c> as the single byte <c>A3</c>.
/// </summary>
internal static class ImportText
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    /// <summary>
    /// The file's text, without a byte order mark.
    /// </summary>
    /// <param name="bytes">The file's content.</param>
    public static string Decode(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        if (HasUtf16Mark(bytes))
        {
            using StreamReader reader = new(new MemoryStream(bytes), detectEncodingFromByteOrderMarks: true);

            return reader.ReadToEnd();
        }

        try
        {
            return StrictUtf8.GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            Encoding windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

            return windows1252.GetString(bytes);
        }
    }

    /// <summary>
    /// Whether the bytes start with a UTF-16 byte order mark, either way round.
    /// </summary>
    /// <param name="bytes">The file's content.</param>
    private static bool HasUtf16Mark(byte[] bytes)
    {
        if (bytes.Length < 2)
        {
            return false;
        }

        return (bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF);
    }
}
