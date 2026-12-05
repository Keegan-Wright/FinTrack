using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="ForecastScenario"/> to its table.
/// </summary>
internal sealed class ForecastScenarioConfiguration : AggregateRootConfiguration<ForecastScenario>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<ForecastScenario> builder)
    {
        builder.ToTable("ForecastScenarios");

        // What the user is thinking of changing about their money, encrypted like their transactions
        builder.Property(x => x.Name).Encrypted();

        // Bills, goals and debts aren't foreign keys, a what if outlives them and says the change is gone
        builder.ComplexJsonCollection(x => x.Changes, changes =>
        {
            changes.Property(x => x.Kind).Encrypted();
            changes.Property(x => x.TargetId).Encrypted();
            changes.Property(x => x.Amount).Encrypted();
            changes.Property(x => x.On).Encrypted();
            changes.Property(x => x.Name).Encrypted();
            changes.Property(x => x.Frequency).Encrypted();
            changes.Property(x => x.Repayment).Encrypted();
            changes.Property(x => x.Months).Encrypted();
            changes.Property(x => x.Deposit).Encrypted();
            changes.Property(x => x.ArrivesInAccount).Encrypted();
        });

        builder.HasIndex(x => x.UserId);
    }
}
