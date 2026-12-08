using System.ComponentModel;

namespace FinanceTracker.Contracts.Classifications;

/// <summary>
/// The group to put a tag in.
/// </summary>
public class ChangeTagGroup
{
    /// <summary>
    /// The group, null for none.
    /// </summary>
    [Description("Need, Want or Savings, empty for none")]
    public TagGroup? Group { get; init; }
}
