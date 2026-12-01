using FinanceTracker.Contracts.OpenBanking;

namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// One of the user's connected banks, or one behind accounts shared with them.
/// </summary>
/// <param name="Name">The bank's name, for the other tools' bank filters.</param>
/// <param name="Accounts">The user's accounts with it.</param>
/// <param name="Connection">Active, RenewSoon or Lapsed, null for another person's.</param>
/// <param name="ConnectionEnds">The day the user has to renew it by to keep it updating, null for another
/// person's.</param>
/// <param name="RegularPaymentsFrom">The day its standing orders and direct debits are from, if it's released
/// any.</param>
public sealed record BankSummary(string Name, List<string> Accounts, ConsentState? Connection,
    DateOnly? ConnectionEnds, DateOnly? RegularPaymentsFrom);
