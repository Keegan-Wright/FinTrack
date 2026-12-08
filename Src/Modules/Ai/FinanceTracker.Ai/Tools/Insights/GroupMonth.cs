namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// A month's money in and spending on needs, wants and savings.
/// </summary>
/// <param name="Month">The month, as yyyy-MM.</param>
/// <param name="MoneyIn">Money in, apart from moves between the user's own accounts.</param>
/// <param name="Needs">Spent on tags grouped as needs.</param>
/// <param name="Wants">Spent on tags grouped as wants.</param>
/// <param name="Savings">Put towards tags grouped as savings.</param>
/// <param name="Other">Spent on tags in no group, or with no tag.</param>
/// <param name="NeedsShare">Needs as a percentage of money in, null when nothing came in.</param>
/// <param name="WantsShare">Wants as a percentage of money in, null when nothing came in.</param>
/// <param name="SavingsShare">Savings as a percentage of money in, null when nothing came in.</param>
public sealed record GroupMonth(string Month, decimal MoneyIn, decimal Needs, decimal Wants, decimal Savings,
    decimal Other, int? NeedsShare, int? WantsShare, int? SavingsShare);
