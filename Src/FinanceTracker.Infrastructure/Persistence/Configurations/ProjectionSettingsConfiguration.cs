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
        builder.Property(x => x.AddedStaysLevel).Encrypted();
        builder.Property(x => x.GoalAmount).Encrypted();
        builder.Property(x => x.GoalAge).Encrypted();
        builder.Property(x => x.GoalLeavesHomeOut).Encrypted();
        builder.Ignore(x => x.Goal);

        builder.ComplexProperty(x => x.GrowthRates, rates =>
        {
            rates.Property(x => x.Property).HasColumnName("GrowthRates_Property").Encrypted();
            rates.Property(x => x.Pension).HasColumnName("GrowthRates_Pension").Encrypted();
            rates.Property(x => x.Investments).HasColumnName("GrowthRates_Investments").Encrypted();
            rates.Property(x => x.Vehicle).HasColumnName("GrowthRates_Vehicle").Encrypted();
            rates.Property(x => x.Cash).HasColumnName("GrowthRates_Cash").Encrypted();
            rates.Property(x => x.Other).HasColumnName("GrowthRates_Other").Encrypted();
        });

        builder.ComplexProperty(x => x.Swings, swings =>
        {
            swings.Property(x => x.Property).HasColumnName("Swings_Property").Encrypted();
            swings.Property(x => x.Pension).HasColumnName("Swings_Pension").Encrypted();
            swings.Property(x => x.Investments).HasColumnName("Swings_Investments").Encrypted();
            swings.Property(x => x.Vehicle).HasColumnName("Swings_Vehicle").Encrypted();
            swings.Property(x => x.Cash).HasColumnName("Swings_Cash").Encrypted();
            swings.Property(x => x.Other).HasColumnName("Swings_Other").Encrypted();
        });

        builder.ComplexJsonCollection(x => x.Withdrawals, withdrawals =>
        {
            withdrawals.Property(x => x.Name).Encrypted();
            withdrawals.Property(x => x.Amount).Encrypted();
            withdrawals.Property(x => x.Age).Encrypted();
            withdrawals.Property(x => x.TakenFrom).Encrypted();
            withdrawals.Property(x => x.IsKeptAsCash).Encrypted();
        });

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
