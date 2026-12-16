using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="TransactionImport"/> to its table.
/// </summary>
internal sealed class TransactionImportConfiguration : AggregateRootConfiguration<TransactionImport>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<TransactionImport> builder)
    {
        builder.ToTable("TransactionImports");

        builder.HasOne<BankAccount>()
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        // A file's name can hold an account number, and the days and count say what history there is, so they're
        // encrypted like a transaction's details, and how it was read with them
        builder.Property(x => x.FileName).Encrypted();
        builder.Property(x => x.From).Encrypted();
        builder.Property(x => x.To).Encrypted();
        builder.Property(x => x.TransactionCount).Encrypted();
        builder.Property(x => x.ReadAs).Encrypted();
    }
}
