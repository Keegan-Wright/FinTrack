namespace FinanceTracker.Tokens;

/// <summary>
/// Which requests need a personal access token that can make changes, for <see cref="TokenAccessHandler"/> and the
/// OpenAPI document. Such a token can read as well, see <see cref="TokenReads"/>.
/// </summary>
public static class TokenWrites
{
    /// <summary>
    /// Whether an endpoint with <paramref name="metadata"/> is one of the few changes opened to tokens, marked
    /// <see cref="TokenAccessExtensions.WritableWithToken"/>.
    /// </summary>
    /// <param name="metadata">The endpoint's metadata.</param>
    public static bool Allows(IEnumerable<object> metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        return metadata.OfType<TokenWritableMetadata>().Any();
    }
}
