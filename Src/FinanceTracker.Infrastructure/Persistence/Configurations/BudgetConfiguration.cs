using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Budget"/> to its table.
/// </summary>
internal sealed class BudgetConfiguration : AggregateRootConfiguration<Budget>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable("Budgets");
        builder.BelongsToHouseholdMember();

        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.RolloverMode).Encrypted();
        builder.Property(x => x.CountsTransfersOut).Encrypted();
        builder.Ignore(x => x.FirstMonth);
        builder.Ignore(x => x.IsOneOff);

        // Null for a monthly budget
        builder.ComplexProperty(x => x.OneOff, oneOff =>
        {
            oneOff.Property(x => x.StartsOn).HasColumnName("OneOff_StartsOn").Encrypted();
            oneOff.Property(x => x.EndsOn).HasColumnName("OneOff_EndsOn").Encrypted();
            oneOff.Property(x => x.CountsFrom).HasColumnName("OneOff_CountsFrom").Encrypted();
            oneOff.Property(x => x.Total).HasColumnName("OneOff_Total").Encrypted();
            oneOff.Property(x => x.KeepsOutOfMonthly).HasColumnName("OneOff_KeepsOutOfMonthly").Encrypted();
        });

        // Outlives its goal, it just stops being saved up for in one, as a bill does
        builder.HasOne<SavingsGoal>()
            .WithMany()
            .HasForeignKey(x => x.SavingsGoalId)
            .OnDelete(DeleteBehavior.SetNull);

        // Ids, like a transaction's own tag ids, read with the budget and never queried on their own
        builder.PrimitiveCollection(x => x.TagIds).HasField("_tagIds");
        builder.PrimitiveCollection(x => x.AccountIds).HasField("_accountIds");

        builder.ComplexJsonCollection(x => x.Limits, limits =>
        {
            limits.Property(x => x.From).Encrypted();
            limits.Property(x => x.Amount).Encrypted();
        });
    }
}
