using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Sharing;

/// <summary>
/// Someone other than its owner changing a thing shared with them, e.g. Sam tagging one of Alex's transactions. Kept
/// for <see cref="KeptFor"/>, for the owner to see on the Sharing page.
/// </summary>
public sealed class SharingActivity : AggregateRoot
{
    /// <summary>
    /// How long it's kept.
    /// </summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(90);

    [Obsolete("EF Use Only")]
    private SharingActivity()
    {
    }

    /// <param name="ownerId">Whose thing it is.</param>
    /// <param name="actorId">Who changed it.</param>
    /// <param name="thing">What kind of thing it is.</param>
    /// <param name="thingId">Which it is.</param>
    /// <param name="change">What they did.</param>
    /// <param name="at">When.</param>
    /// <exception cref="ArgumentException">The owner changed it themselves.</exception>
    public SharingActivity(Guid ownerId, Guid actorId, SharedThing thing, Guid thingId, SharedChange change,
        DateTime at) : base(ownerId)
    {
        if (actorId == ownerId)
        {
            throw new ArgumentException("Only someone other than the owner's changes are kept.", nameof(actorId));
        }

        ActorId = actorId;
        Thing = thing;
        ThingId = thingId;
        Change = change;
        At = at;
    }

    /// <summary>
    /// Who changed it.
    /// </summary>
    public Guid ActorId { get; private set; }

    /// <summary>
    /// What kind of thing it is.
    /// </summary>
    public SharedThing Thing { get; private set; }

    /// <summary>
    /// Which it is.
    /// </summary>
    public Guid ThingId { get; private set; }

    /// <summary>
    /// What they did.
    /// </summary>
    public SharedChange Change { get; private set; }

    /// <summary>
    /// When.
    /// </summary>
    public DateTime At { get; private set; }
}
