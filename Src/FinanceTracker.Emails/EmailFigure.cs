namespace FinanceTracker.Emails;

/// <summary>
/// A figure a notification email lists under its message, e.g. a review's money in.
/// </summary>
/// <param name="Label">What it is, e.g. <c>Money in</c>.</param>
/// <param name="Value">The figure as shown, e.g. <c>£2,400.00</c>.</param>
public sealed record EmailFigure(string Label, string Value);
