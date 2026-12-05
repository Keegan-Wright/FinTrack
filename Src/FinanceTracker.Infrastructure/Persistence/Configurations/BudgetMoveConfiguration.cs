using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="BudgetMove"/> to its table.
/// </summary>
internal sealed class BudgetMoveConfiguration : AggregateRootConfiguration<BudgetMove>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<BudgetMove> builder)
    {
        builder.ToTable("BudgetMoves");

        // When and how much, encrypted like the budgets' limits
        builder.Property(x => x.MonthStart).Encrypted();
        builder.Property(x => x.Amount).Encrypted();
        builder.Property(x => x.Note).Encrypted();
        builder.Ignore(x => x.Month);

        // A move goes with either of its budgets, and the other's months are worked out without it. Kept in the clear
        // so a budget's moves are found without decrypting every one
        builder.HasOne<Budget>()
            .WithMany()
            .HasForeignKey(x => x.FromBudgetId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Budget>()
            .WithMany()
            .HasForeignKey(x => x.ToBudgetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
