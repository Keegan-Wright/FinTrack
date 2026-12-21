using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="ProjectionSettings"/> to its table.
/// </summary>
internal sealed class ProjectionSettingsConfiguration : AggregateRootConfiguration<ProjectionSettings>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<ProjectionSettings> builder)
    {
        builder.ToTable("ProjectionSettings");

        // When they were born and what they save say who they are and what they earn, so all encrypted
        builder.Property(x => x.BornIn).Encrypted();
        builder.Property(x => x.TargetAge).Encrypted();
        builder.Property(x => x.Inflation).Encrypted();
        builder.Property(x => x.MonthlySaving).Encrypted();
        builder.Property(x => x.AddFreedPayments).Encrypted();

        builder.ComplexProperty(x => x.GrowthRates, rates =>
        {
            rates.Property(x => x.Property).HasColumnName("GrowthRates_Property").Encrypted();
            rates.Property(x => x.Pension).HasColumnName("GrowthRates_Pension").Encrypted();
            rates.Property(x => x.Investments).HasColumnName("GrowthRates_Investments").Encrypted();
            rates.Property(x => x.Vehicle).HasColumnName("GrowthRates_Vehicle").Encrypted();
            rates.Property(x => x.Cash).HasColumnName("GrowthRates_Cash").Encrypted();
            rates.Property(x => x.Other).HasColumnName("GrowthRates_Other").Encrypted();
        });

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
