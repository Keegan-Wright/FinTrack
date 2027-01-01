using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="PaydayAllocation"/> to its table.
/// </summary>
internal sealed class PaydayAllocationConfiguration : AggregateRootConfiguration<PaydayAllocation>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<PaydayAllocation> builder)
    {
        builder.ToTable("PaydayAllocations");

        // How the user shares out their pay, encrypted like their transactions
        builder.Property(x => x.Basis).Encrypted();
        builder.Property(x => x.FixedAmount).Encrypted();
        builder.Property(x => x.Sharing).Encrypted();
        builder.Property(x => x.IsShownToPayers).Encrypted();

        // No foreign key to the account. An allocation outlives its account being disconnected, and asks for
        // another. Joint account merges move it, see JointAccounts
        builder.ComplexJsonCollection(x => x.Lines, lines =>
        {
            lines.Property(x => x.Kind).Encrypted();
            lines.Property(x => x.Destination).Encrypted();
            lines.Property(x => x.Amount).Encrypted();
            lines.Property(x => x.Name).Encrypted();
            lines.Property(x => x.Value).Encrypted();
            lines.Property(x => x.FullLimit).Encrypted();
        });

        builder.ComplexJsonCollection(x => x.Payers, payers => payers.Property(x => x.Kept).Encrypted());

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
