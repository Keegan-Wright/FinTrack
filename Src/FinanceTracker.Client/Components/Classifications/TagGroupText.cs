using FinanceTracker.Contracts.Classifications;

namespace FinanceTracker.Client.Components.Classifications;

/// <summary>
/// How needs, wants and savings are written on the pages.
/// </summary>
public static class TagGroupText
{
    /// <summary>
    /// A group's name, as a choice or a label.
    /// </summary>
    /// <param name="group">The group, null for none.</param>
    public static string Name(TagGroup? group) => group switch
    {
        TagGroup.Need => "Need",
        TagGroup.Want => "Want",
        TagGroup.Savings => "Savings",
        _ => "None"
    };

    /// <summary>
    /// A group's name as a heading for its money, e.g. "Needs".
    /// </summary>
    /// <param name="group">The group.</param>
    public static string Plural(TagGroup group) => group switch
    {
        TagGroup.Need => "Needs",
        TagGroup.Want => "Wants",
        _ => "Savings"
    };

    /// <summary>
    /// A group as it reads in a sentence, e.g. "a need".
    /// </summary>
    /// <param name="group">The group.</param>
    public static string InSentence(TagGroup group) => group switch
    {
        TagGroup.Need => "a need",
        TagGroup.Want => "a want",
        _ => "savings"
    };
}
