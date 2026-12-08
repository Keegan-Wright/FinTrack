using FinanceTracker.Domain.Places;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="PlaceRename"/> to its table.
/// </summary>
internal sealed class PlaceRenameConfiguration : AggregateRootConfiguration<PlaceRename>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<PlaceRename> builder)
    {
        builder.ToTable("PlaceRenames");

        // Where the user shops, encrypted like their transactions' descriptions. So one per place per user is kept by
        // the service, not an index
        builder.Property(x => x.Key).Encrypted();
        builder.Property(x => x.Name).Encrypted();
    }
}
