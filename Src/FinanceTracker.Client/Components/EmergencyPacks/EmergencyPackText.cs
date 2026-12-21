using FinanceTracker.Contracts.EmergencyPacks;

namespace FinanceTracker.Client.Components.EmergencyPacks;

/// <summary>
/// The words the pack's section uses.
/// </summary>
public static class EmergencyPackText
{
    /// <summary>
    /// e.g. <c>Solicitor · 01234 567890 · name@example.com</c>, null when there's nothing but their name.
    /// </summary>
    /// <param name="contact">The person.</param>
    public static string? Details(PackContact contact)
    {
        List<string> parts = new[] { contact.Role, contact.Phone, contact.Email }
            .Where(static x => !string.IsNullOrWhiteSpace(x))
            .Select(static x => x!)
            .ToList();

        if (parts.Count == 0)
        {
            return null;
        }

        return string.Join(" · ", parts);
    }
}
