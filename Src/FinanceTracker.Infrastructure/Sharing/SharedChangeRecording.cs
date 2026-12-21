using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Sharing;

namespace FinanceTracker.Infrastructure.Sharing;

/// <summary>
/// Keeps what a person changes of someone else's shared things, for the owner to see on Sharing, see
/// <see cref="SharingActivity"/>. Called where sharing lets someone change another person's things.
/// </summary>
public static class SharedChangeRecording
{
    extension(FinanceTrackerContext context)
    {
        /// <summary>
        /// Adds that <paramref name="actorId"/> made <paramref name="change"/> to <paramref name="thing"/>, saved
        /// with the change itself. Nothing when it's their own.
        /// </summary>
        /// <param name="actorId">Who made the change, the signed in user.</param>
        /// <param name="thing">What was changed.</param>
        /// <param name="kind">What kind of thing it is.</param>
        /// <param name="change">What they did.</param>
        public void RecordSharedChange(Guid actorId, AggregateRoot thing, SharedThing kind, SharedChange change)
        {
            ArgumentNullException.ThrowIfNull(thing);

            if (thing.UserId == actorId)
            {
                return;
            }

            context.SharingActivities.Add(new SharingActivity(thing.UserId, actorId, kind, thing.Id, change,
                context.TimeProvider.UtcNow));
        }
    }
}
