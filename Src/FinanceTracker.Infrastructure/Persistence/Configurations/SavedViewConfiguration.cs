using FinanceTracker.Domain.SavedViews;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="SavedView"/> to its table.
/// </summary>
internal sealed class SavedViewConfiguration : AggregateRootConfiguration<SavedView>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<SavedView> builder)
    {
        builder.ToTable("SavedViews");
        // The filters name tags, accounts and searches, so they're kept as private as the transactions
        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Link).Encrypted();
        builder.HasIndex(x => x.UserId);
    }
}
