using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// One of an <see cref="AppRule"/>'s actions, adding a tag, giving a note or marking a transfer.
/// </summary>
/// <param name="Type">What it does.</param>
/// <param name="Text">The tag's name or the note, null for a transfer.</param>
internal sealed record AppRuleAction(RuleActionType Type, string? Text = null);
