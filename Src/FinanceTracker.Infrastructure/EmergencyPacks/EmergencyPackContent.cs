using FinanceTracker.Domain.EmergencyPacks;

namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// Everything that goes in the user's pack, gathered once to be printed.
/// </summary>
/// <param name="Owner">Whose pack it is, their first and last name.</param>
/// <param name="MadeOn">Today where the user is.</param>
/// <param name="Contacts">The people to contact.</param>
/// <param name="Notes">The free text section, null for none.</param>
/// <param name="Accounts">Their bank accounts and cards.</param>
/// <param name="Assets">Their home, pensions, investments and the like.</param>
/// <param name="Renewals">Their insurance, MOTs, passports and the like.</param>
/// <param name="Debts">What they owe.</param>
/// <param name="Bills">What they pay regularly.</param>
public sealed record EmergencyPackContent(
    string Owner,
    DateOnly MadeOn,
    IReadOnlyList<PackContact> Contacts,
    string? Notes,
    IReadOnlyList<PackRow> Accounts,
    IReadOnlyList<PackRow> Assets,
    IReadOnlyList<PackRow> Renewals,
    IReadOnlyList<PackRow> Debts,
    IReadOnlyList<PackRow> Bills);
