using FinanceTracker.Domain.Dashboard;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="DashboardLayout"/> to its table, one row per user.
/// </summary>
internal sealed class DashboardLayoutConfiguration : AggregateRootConfiguration<DashboardLayout>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<DashboardLayout> builder)
    {
        builder.ToTable("DashboardLayouts");
        builder.PrimitiveCollection(x => x.Order).HasField("_order");
        builder.PrimitiveCollection(x => x.Hidden).HasField("_hidden");
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
