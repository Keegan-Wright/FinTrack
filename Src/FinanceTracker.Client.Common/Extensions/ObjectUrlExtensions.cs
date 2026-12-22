using Microsoft.JSInterop;

namespace FinanceTracker.Client.Common.Extensions;

/// <summary>
/// Shows files the app has fetched, e.g. a document's photo, from an address in the browser.
/// </summary>
public static class ObjectUrlExtensions
{
    /// <summary>
    /// The script function that makes the address, in the app's <c>js/app.js</c>.
    /// </summary>
    internal const string CreateFunction = "ftCreateObjectUrl";

    /// <summary>
    /// The script function that lets the address go.
    /// </summary>
    internal const string RevokeFunction = "ftRevokeObjectUrl";

    extension(IJSRuntime js)
    {
        /// <summary>
        /// An address in the browser <paramref name="content"/> can be shown from, e.g. as an image's source. Kept
        /// until <see cref="RevokeObjectUrlAsync"/>.
        /// </summary>
        /// <param name="contentType">The file's media type.</param>
        /// <param name="content">The file's bytes.</param>
        /// <param name="cancellationToken">Stops the work.</param>
        /// <returns>The address, null when the browser couldn't make one.</returns>
        public async Task<string?> CreateObjectUrlAsync(string contentType, Stream content,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(content);

            using DotNetStreamReference reference = new(content, leaveOpen: true);

            try
            {
                return await js.InvokeAsync<string>(CreateFunction, cancellationToken, contentType, reference);
            }
            catch (JSException)
            {
                return null;
            }
        }

        /// <summary>
        /// Lets go of an address from <see cref="CreateObjectUrlAsync"/>, freeing the file's memory.
        /// </summary>
        /// <param name="url">The address.</param>
        public async Task RevokeObjectUrlAsync(string url)
        {
            try
            {
                await js.InvokeVoidAsync(RevokeFunction, url);
            }
            catch (JSDisconnectedException)
            {
                // The page has gone, and the address with it
            }
        }
    }
}
