using Microsoft.Extensions.Configuration;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// Turns a page's path into the link a tool's result carries, a full address when the install's public address is
/// known, so an AI client outside FinTrack can open it.
/// </summary>
/// <param name="configuration">The app's settings, for <see cref="PublicUrlVariable"/>.</param>
public sealed class PageLinks(IConfiguration configuration)
{
    /// <summary>
    /// The environment variable giving the install's public address, the core's own.
    /// </summary>
    public const string PublicUrlVariable = "FINTRACK_PUBLIC_URL";

    /// <summary>
    /// The link to <paramref name="path"/>, under the public address when it's set, the path alone when it isn't.
    /// </summary>
    /// <param name="path">The page's path, one of the tools' page paths.</param>
    public string For(string path)
    {
        string? publicUrl = configuration[PublicUrlVariable];
        if (string.IsNullOrWhiteSpace(publicUrl))
        {
            return path;
        }

        return $"{publicUrl.TrimEnd('/')}{path}";
    }

    /// <summary>
    /// The path of a link <see cref="For"/> made, one of the tools' page paths, null when it isn't one.
    /// </summary>
    /// <param name="link">The link.</param>
    public static string? PathOf(string link) =>
        ToolLinks.All.FirstOrDefault(path => link.EndsWith(path, StringComparison.Ordinal));
}
