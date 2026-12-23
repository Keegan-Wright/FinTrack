using FinanceTracker.Domain.Debts;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="DebtPayoffSettings"/> to its table.
/// </summary>
internal sealed class DebtPayoffSettingsConfiguration : AggregateRootConfiguration<DebtPayoffSettings>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<DebtPayoffSettings> builder)
    {
        builder.ToTable("DebtPayoffSettings");

        // What they can spare a month says what they earn, so all encrypted as the debts are
        builder.Property(x => x.Strategy).Encrypted();
        builder.Property(x => x.Extra).Encrypted();
        builder.Property(x => x.IncludeMortgages).Encrypted();

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
