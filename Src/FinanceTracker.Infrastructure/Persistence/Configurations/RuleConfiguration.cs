using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Rule"/> to its table.
/// </summary>
internal sealed class RuleConfiguration : AggregateRootConfiguration<Rule>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Rule> builder)
    {
        builder.ToTable("Rules");

        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.MatchMode).Encrypted();
        builder.Property(x => x.IsEnabled).Encrypted();
        builder.Property(x => x.StopProcessing).Encrypted();

        // Rules are loaded by user and run in order
        builder.HasIndex(x => new { x.UserId, x.Order });

        // Conditions and actions hold what a user looks for in their transactions and what's done with them, so they're
        // encrypted.
        builder.ComplexJsonCollection(x => x.Conditions, conditions =>
        {
            conditions.Property(x => x.Field).Encrypted();
            conditions.Property(x => x.Operator).Encrypted();
            conditions.Property(x => x.IgnoreCase).Encrypted();
            conditions.Property(x => x.Value).Encrypted();
            conditions.Property(x => x.SecondValue).Encrypted();
        });

        builder.ComplexJsonCollection(x => x.Actions, actions =>
        {
            actions.Property(x => x.Type).Encrypted();
            actions.Property(x => x.BankClassification).Encrypted();
            actions.Property(x => x.Note).Encrypted();
        });
    }
}
