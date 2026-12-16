using FinanceTracker.Domain.Common;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// Reads uploaded files.
/// </summary>
public static class StreamExtensions
{
    /// <summary>
    /// How much is read at a time.
    /// </summary>
    private const int ChunkSize = 81920;

    extension(Stream content)
    {
        /// <summary>
        /// The whole of the stream, refused once it's past <paramref name="maxSize"/> rather than read whole first.
        /// </summary>
        /// <param name="maxSize">The most it can be, in bytes.</param>
        /// <param name="tooBig">What the user is told when it's bigger, e.g. that a document can be up to 10 MB.
        /// </param>
        /// <param name="cancellationToken">Stops the work.</param>
        /// <exception cref="DomainRuleException">It's bigger than <paramref name="maxSize"/>.</exception>
        public async Task<byte[]> ReadUpToAsync(long maxSize, string tooBig, CancellationToken cancellationToken)
        {
            using MemoryStream buffer = new();
            byte[] chunk = new byte[ChunkSize];
            int read;

            while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > maxSize)
                {
                    throw new DomainRuleException(tooBig);
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }
    }
}
