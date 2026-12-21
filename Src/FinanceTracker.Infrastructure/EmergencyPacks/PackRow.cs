namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// One line in a section of the pack, e.g. an account or a renewal.
/// </summary>
/// <param name="Name">What the user calls it.</param>
/// <param name="With">Who it's with, e.g. the bank or the insurer, null for not known.</param>
/// <param name="Details">What else helps find it, e.g. a policy number or the last 4 digits, null for nothing.</param>
/// <param name="Whose">Joint, or whose it is when it's shared with the user, null when it's the user's own.</param>
public sealed record PackRow(string Name, string? With, string? Details, string? Whose);
