using System.Globalization;
using System.Net;
using FinanceTracker.Ai.Contracts.Chat;
using MudBlazor;

namespace FinanceTracker.Ai.Client.Chat;

/// <summary>
/// The chat in words.
/// </summary>
internal static class AiChatText
{
    /// <summary>
    /// What a user is told under an answer that didn't finish or has nothing in it, null for one that did.
    /// </summary>
    /// <param name="entry">The question and its answer.</param>
    public static string? Ending(ChatEntry entry)
    {
        if (entry.State is null)
        {
            return "This wasn't answered.";
        }

        if (entry.State == AiAnswerState.Stopped)
        {
            return "Stopped before it finished.";
        }

        if (entry.State == AiAnswerState.Failed)
        {
            return Failed(entry.Failure);
        }

        if (string.IsNullOrWhiteSpace(entry.Text))
        {
            return "The model finished without an answer, try asking again.";
        }

        return null;
    }

    /// <summary>
    /// What a user is told when a question couldn't be asked.
    /// </summary>
    /// <param name="status">What the server answered, null when it couldn't be reached.</param>
    public static string Refused(HttpStatusCode? status) => status switch
    {
        HttpStatusCode.Forbidden => "AI is off for you, turn it on in Your profile",
        HttpStatusCode.NotFound => "That conversation or model is gone, refresh to see what's there",
        HttpStatusCode.Conflict => "Another answer is still on its way, try again once it's done",
        HttpStatusCode.ServiceUnavailable => "The AI server couldn't be reached, try again later",
        _ => "Couldn't ask that, try again"
    };

    /// <summary>
    /// When something was said, where the user is.
    /// </summary>
    /// <param name="time">The time, in UTC.</param>
    public static string Time(DateTime time) =>
        time.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);

    /// <summary>
    /// When an answer ended, how long it took, and what the model read and wrote where it's known.
    /// </summary>
    /// <param name="stats">The answer's.</param>
    public static IEnumerable<string> Facts(AiAnswerStats stats)
    {
        yield return Time(stats.EndedAt);
        yield return $"Took {Duration(stats.Duration)}";

        if (stats is { TokensRead: { } read, TokensWritten: { } written })
        {
            yield return string.Create(CultureInfo.CurrentCulture, $"{read:N0} tokens read, {written:N0} written");
        }
    }

    /// <summary>
    /// Whether an amount in an answer is in the data.
    /// </summary>
    /// <param name="check">The amount.</param>
    public static string Check(AiAmountCheck check)
    {
        if (check.FoundIn is { } source)
        {
            return $"{check.Amount} is in the data from {source}";
        }

        return $"{check.Amount} isn't in the data looked up, so it was worked out or it's wrong";
    }

    /// <summary>
    /// Goes beside <see cref="Check"/>.
    /// </summary>
    /// <param name="check">The amount.</param>
    public static string CheckIcon(AiAmountCheck check) =>
        check.FoundIn is null ? Icons.Material.Outlined.WarningAmber : Icons.Material.Outlined.Check;

    /// <summary>
    /// The colour of <see cref="CheckIcon"/>.
    /// </summary>
    /// <param name="check">The amount.</param>
    public static Color CheckColor(AiAmountCheck check) =>
        check.FoundIn is null ? Color.Warning : Color.Success;

    /// <summary>
    /// How long something took, e.g. <c>4.5s</c> or <c>1m 32s</c>.
    /// </summary>
    /// <param name="duration">How long.</param>
    private static string Duration(TimeSpan duration)
    {
        if (duration < TimeSpan.FromMinutes(1))
        {
            return string.Create(CultureInfo.CurrentCulture, $"{duration.TotalSeconds:0.0}s");
        }

        return string.Create(CultureInfo.CurrentCulture, $"{(int)duration.TotalMinutes}m {duration.Seconds}s");
    }

    /// <summary>
    /// Why an answer failed.
    /// </summary>
    /// <param name="failure">Why, null when it isn't known.</param>
    private static string Failed(AiFailure? failure) => failure switch
    {
        AiFailure.Unavailable => "The AI server stopped answering, try again later.",
        AiFailure.ModelMissing => "That model is no longer installed, choose another.",
        _ => "Something went wrong before it finished."
    };
}
