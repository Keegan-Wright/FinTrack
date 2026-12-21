using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.EmergencyPacks;

/// <summary>
/// What the user adds to their "if something happens to me" pack themselves, the people to contact and one free text
/// section, and when they last made it. One per user, never shared, as each person makes their own.
/// </summary>
public sealed class EmergencyPack : AggregateRoot
{
    /// <summary>
    /// The most people it can list.
    /// </summary>
    public const int MaxContacts = 20;

    /// <summary>
    /// How many months after making one the user is reminded to make it again.
    /// </summary>
    public const int RemindAfterMonths = 6;

    private readonly List<PackContact> _contacts = [];

    [Obsolete("EF Use Only")]
    private EmergencyPack()
    {
    }

    /// <param name="userId">Whose it is.</param>
    public EmergencyPack(Guid userId) : base(userId)
    {
    }

    /// <summary>
    /// Anything else whoever reads it should know, e.g. where the will is kept, null for nothing.
    /// </summary>
    public string? Notes { get; private set; }

    /// <summary>
    /// The people to contact, in the user's order.
    /// </summary>
    public IReadOnlyList<PackContact> Contacts => _contacts.AsReadOnly();

    /// <summary>
    /// The day the user last made it, null for never.
    /// </summary>
    public DateOnly? LastMadeOn { get; private set; }

    /// <summary>
    /// The day the user is next reminded to make it again, null until they've made one.
    /// </summary>
    public DateOnly? RemindOn => LastMadeOn?.AddMonths(RemindAfterMonths);

    /// <summary>
    /// Changes the free text section, blank for none.
    /// </summary>
    /// <param name="notes">What the user wrote.</param>
    public void ChangeNotes(string? notes) => Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    /// <summary>
    /// Replaces the people to contact with <paramref name="contacts"/>, in their order.
    /// </summary>
    /// <param name="contacts">Who to contact.</param>
    /// <exception cref="DomainRuleException">There are more than <see cref="MaxContacts"/>.</exception>
    public void ReplaceContacts(IEnumerable<PackContact> contacts)
    {
        List<PackContact> trimmed = contacts.Select(Trimmed).ToList();

        if (trimmed.Count > MaxContacts)
        {
            throw new DomainRuleException($"A pack lists at most {MaxContacts} people.");
        }

        _contacts.Clear();
        _contacts.AddRange(trimmed);
    }

    /// <summary>
    /// Says it was made on <paramref name="day"/>, so the reminder waits another <see cref="RemindAfterMonths"/>
    /// months.
    /// </summary>
    /// <param name="day">Today where the user is.</param>
    public void Made(DateOnly day) => LastMadeOn = day;

    /// <summary>
    /// Whether the user should be reminded to make it again on <paramref name="today"/>.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    public bool IsReminderDue(DateOnly today) => RemindOn is { } remindOn && remindOn <= today;

    /// <summary>
    /// The contact with its text trimmed and blanks made null, its name required.
    /// </summary>
    /// <param name="contact">The contact as given.</param>
    private static PackContact Trimmed(PackContact contact)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contact.Name);

        return new PackContact(contact.Name.Trim(), NullIfBlank(contact.Role), NullIfBlank(contact.Phone),
            NullIfBlank(contact.Email));
    }

    /// <summary>
    /// The text trimmed, or null when it's blank.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
