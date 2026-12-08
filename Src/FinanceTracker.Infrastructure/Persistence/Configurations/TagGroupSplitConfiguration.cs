using FinanceTracker.Domain.Classifications;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="TagGroupSplit"/> to its table.
/// </summary>
internal sealed class TagGroupSplitConfiguration : AggregateRootConfiguration<TagGroupSplit>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<TagGroupSplit> builder)
    {
        builder.ToTable("TagGroupSplits");

        // How the user means to share out their money, encrypted like their other settings
        builder.Property(x => x.Needs).Encrypted();
        builder.Property(x => x.Wants).Encrypted();
        builder.Property(x => x.Savings).Encrypted();

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
