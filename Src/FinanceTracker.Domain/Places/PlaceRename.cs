using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Places;

/// <summary>
/// A name the user gave a place, in place of the one from the bank's descriptions, see <see cref="PlaceNames"/>.
/// Giving two places the same name merges them. One per place the bank names, per user.
/// </summary>
public sealed class PlaceRename : AggregateRoot
{
    /// <summary>
    /// The longest a name can be.
    /// </summary>
    public const int MaxNameLength = 100;

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private PlaceRename()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="bankName">The place's name from the bank's descriptions.</param>
    /// <param name="name">What the user calls it.</param>
    /// <exception cref="DomainRuleException">Either name is empty, or the new one is too long.</exception>
    public PlaceRename(Guid userId, string bankName, string name) : base(userId)
    {
        ArgumentNullException.ThrowIfNull(bankName);

        Key = PlaceNames.Key(bankName);

        if (Key.Length == 0)
        {
            throw new DomainRuleException("A place needs a name with letters or numbers in.");
        }

        Rename(name);
    }

    /// <summary>
    /// The place the bank names, by its <see cref="PlaceNames.Key"/>.
    /// </summary>
    public string Key { get; private set; }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// Gives it another name.
    /// </summary>
    /// <param name="name">The new name.</param>
    /// <exception cref="DomainRuleException">The name is empty or too long.</exception>
    [MemberNotNull(nameof(Name))]
    public void Rename(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        string trimmed = name.Trim();

        if (PlaceNames.Key(trimmed).Length == 0)
        {
            throw new DomainRuleException("A place needs a name with letters or numbers in.");
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw new DomainRuleException($"A place's name can't be longer than {MaxNameLength} characters.");
        }

        Name = trimmed;
    }
}
