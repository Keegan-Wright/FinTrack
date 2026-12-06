using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Classifications;

/// <summary>
/// A user defined tag that can be applied to transactions alongside the provider classifications
/// </summary>
public sealed class CustomClassification : AggregateRoot
{
    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private CustomClassification()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="tag">The tag's name.</param>
    public CustomClassification(Guid userId, string tag) : base(userId) => Rename(tag);

    /// <summary>
    /// The tag's name.
    /// </summary>
    public string Tag { get; private set; }

    /// <summary>
    /// Changes the tag's name.
    /// </summary>
    /// <param name="tag">The new name.</param>
    [MemberNotNull(nameof(Tag))]
    public void Rename(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        Tag = tag;
    }

    /// <summary>
    /// Which of needs, wants and savings its money counts towards, null for none.
    /// </summary>
    public TagGroup? Group { get; private set; }

    /// <summary>
    /// Puts it in a group, or in none.
    /// </summary>
    /// <param name="group">The group, null for none.</param>
    public void ChangeGroup(TagGroup? group) => Group = group;
}
