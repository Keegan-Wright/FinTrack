using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="PaydayAllocationMonth"/> to its table.
/// </summary>
internal sealed class PaydayAllocationMonthConfiguration : AggregateRootConfiguration<PaydayAllocationMonth>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<PaydayAllocationMonth> builder)
    {
        builder.ToTable("PaydayAllocationMonths");

        // When the user's paid and how they shared it out, encrypted like their transactions
        builder.Property(x => x.PayDay).Encrypted();
        builder.Property(x => x.NextPayDay).Encrypted();
        builder.Property(x => x.Key).Encrypted();
        builder.Property(x => x.Amount).Encrypted();
        builder.Property(x => x.IsExpected).Encrypted();

        // Lines and accounts aren't foreign keys, a payday's record outlives them. Joint account merges move the
        // accounts, see JointAccounts
        builder.ComplexJsonCollection(x => x.Lines, lines =>
        {
            lines.Property(x => x.Kind).Encrypted();
            lines.Property(x => x.Name).Encrypted();
            lines.Property(x => x.Destination).Encrypted();
            lines.Property(x => x.Given).Encrypted();
            lines.Property(x => x.AmountThisMonth).Encrypted();
            lines.Property(x => x.Progress).Encrypted();
            lines.Property(x => x.DoneOn).Encrypted();
            lines.Property(x => x.KeptOpen).Encrypted();
        });

        builder.ComplexJsonCollection(x => x.People, people =>
        {
            people.Property(x => x.Name).Encrypted();
            people.Property(x => x.Income).Encrypted();
            people.Property(x => x.IsExpected).Encrypted();
            people.Property(x => x.PaysIn).Encrypted();
        });

        builder.ComplexJsonCollection(x => x.Transfers, transfers =>
        {
            transfers.Property(x => x.Kind).Encrypted();
            transfers.Property(x => x.Amount).Encrypted();
            transfers.Property(x => x.Moved).Encrypted();
            transfers.Property(x => x.Progress).Encrypted();
            transfers.Property(x => x.DoneOn).Encrypted();
            transfers.Property(x => x.KeptOpen).Encrypted();
        });

        // One for each of a user's paydays, found by its key
        string keyBlindIndex = builder.HasBlindIndex(x => x.Key);
        builder.HasIndex(nameof(PaydayAllocationMonth.UserId), keyBlindIndex).IsUnique();
    }
}
