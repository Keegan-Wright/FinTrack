using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Classifications;

/// <summary>
/// The share of money in the user aims to put towards needs, wants and savings, 50/30/20 until they change it. One
/// per user, made when first changed.
/// </summary>
public sealed class TagGroupSplit : AggregateRoot
{
    /// <summary>
    /// The usual share for needs, in percent.
    /// </summary>
    public const int DefaultNeeds = 50;

    /// <summary>
    /// The usual share for wants, in percent.
    /// </summary>
    public const int DefaultWants = 30;

    /// <summary>
    /// The usual share for savings, in percent.
    /// </summary>
    public const int DefaultSavings = 20;

    [Obsolete("EF Use Only")]
    private TagGroupSplit()
    {
    }

    /// <param name="userId">The user it belongs to.</param>
    public TagGroupSplit(Guid userId) : base(userId)
    {
        Needs = DefaultNeeds;
        Wants = DefaultWants;
        Savings = DefaultSavings;
    }

    /// <summary>
    /// The share for needs, in percent.
    /// </summary>
    public int Needs { get; private set; }

    /// <summary>
    /// The share for wants, in percent.
    /// </summary>
    public int Wants { get; private set; }

    /// <summary>
    /// The share for savings, in percent.
    /// </summary>
    public int Savings { get; private set; }

    /// <summary>
    /// Changes the split.
    /// </summary>
    /// <param name="needs">The share for needs, in percent.</param>
    /// <param name="wants">The share for wants, in percent.</param>
    /// <param name="savings">The share for savings, in percent.</param>
    /// <exception cref="DomainRuleException">A share is below 0 or above 100, or they don't add up to 100.</exception>
    public void Change(int needs, int wants, int savings)
    {
        if (!IsAPercent(needs) || !IsAPercent(wants) || !IsAPercent(savings))
        {
            throw new DomainRuleException("Each share must be from 0 to 100.");
        }

        if (needs + wants + savings != 100)
        {
            throw new DomainRuleException("The shares must add up to 100.");
        }

        Needs = needs;
        Wants = wants;
        Savings = savings;
    }

    /// <param name="share">A share, in percent.</param>
    private static bool IsAPercent(int share) => share is >= 0 and <= 100;
}
