using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="SharingActivity"/> to its table.
/// </summary>
internal sealed class SharingActivityConfiguration : AggregateRootConfiguration<SharingActivity>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<SharingActivity> builder)
    {
        builder.ToTable("SharingActivities");

        builder.Property(x => x.Thing).Encrypted();
        builder.Property(x => x.Change).Encrypted();

        // Read by owner and time, and pruned by time
        builder.HasIndex(x => new { x.UserId, x.At });
        builder.HasIndex(x => x.At);

        // What someone did goes with them
        builder.HasOne<FinanceTrackerUser>()
            .WithMany()
            .HasForeignKey(x => x.ActorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
