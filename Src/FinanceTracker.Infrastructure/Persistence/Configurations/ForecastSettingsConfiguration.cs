using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="ForecastSettings"/> to its table.
/// </summary>
internal sealed class ForecastSettingsConfiguration : AggregateRootConfiguration<ForecastSettings>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<ForecastSettings> builder)
    {
        builder.ToTable("ForecastSettings");

        // An amount of the user's money and when they ran short, encrypted like their balances
        builder.Property(x => x.KeepAtLeast).Encrypted();
        builder.Property(x => x.BelowZeroSince).Encrypted();

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
