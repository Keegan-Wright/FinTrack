using FinanceTracker.Domain.TaxYears;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="TaxYearSettings"/> to its table.
/// </summary>
internal sealed class TaxYearSettingsConfiguration : AggregateRootConfiguration<TaxYearSettings>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<TaxYearSettings> builder)
    {
        builder.ToTable("TaxYearSettings");

        // The allowance a higher rate taxpayer picks says what they earn, so encrypted like their balances
        builder.Property(x => x.IsaAllowance).Encrypted();
        builder.Property(x => x.SavingsAllowance).Encrypted();

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
