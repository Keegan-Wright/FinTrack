using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Settlement"/> to its table.
/// </summary>
internal sealed class SettlementConfiguration : AggregateRootConfiguration<Settlement>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Settlement> builder)
    {
        builder.ToTable("Settlements");

        builder.Property(x => x.Direction).Encrypted();
        builder.Property(x => x.Automatic).Encrypted();

        // How much, when and what for, encrypted like the payments. Each user's are few, so they're read whole
        builder.Property(x => x.Amount).Encrypted();
        builder.Property(x => x.SettledOn).Encrypted();
        builder.Property(x => x.Note).Encrypted();

        // A member's settlements go with them
        builder.HasOne<HouseholdMember>()
            .WithMany()
            .HasForeignKey(x => x.HouseholdMemberId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
