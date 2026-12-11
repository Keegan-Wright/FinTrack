using FinanceTracker.Domain.Search;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="RecentSearches"/> to its table, one row per user.
/// </summary>
internal sealed class RecentSearchesConfiguration : AggregateRootConfiguration<RecentSearches>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<RecentSearches> builder)
    {
        builder.ToTable("RecentSearches");
        // What someone searches for can say as much as their transactions
        builder.Property(x => x.Searches).HasField("_searches").Encrypted();
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
