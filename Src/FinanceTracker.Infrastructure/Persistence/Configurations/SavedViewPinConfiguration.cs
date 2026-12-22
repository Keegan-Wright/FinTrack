using FinanceTracker.Domain.SavedViews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="SavedViewPin"/> to its table.
/// </summary>
internal sealed class SavedViewPinConfiguration : AggregateRootConfiguration<SavedViewPin>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<SavedViewPin> builder)
    {
        builder.ToTable("SavedViewPins");
        builder.HasIndex(x => new { x.UserId, x.SavedViewId }).IsUnique();

        // Goes with its view
        builder.HasOne<SavedView>()
            .WithMany()
            .HasForeignKey(x => x.SavedViewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
