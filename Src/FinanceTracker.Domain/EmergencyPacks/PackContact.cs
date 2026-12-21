namespace FinanceTracker.Domain.EmergencyPacks;

/// <summary>
/// Someone to get in touch with if something happens to the user, e.g. their solicitor.
/// </summary>
/// <param name="Name">Who they are.</param>
/// <param name="Role">What they are to the user, e.g. Executor, null for not said.</param>
/// <param name="Phone">Their phone number, null for not said.</param>
/// <param name="Email">Their email address, null for not said.</param>
public sealed record PackContact(string Name, string? Role, string? Phone, string? Email);
