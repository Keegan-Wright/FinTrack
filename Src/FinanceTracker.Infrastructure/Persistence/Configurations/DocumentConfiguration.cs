using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Document"/> to its table. The files themselves are kept outside the database.
/// </summary>
internal sealed class DocumentConfiguration : AggregateRootConfiguration<Document>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Document> builder)
    {
        // For a transaction or a renewal, never both nor neither
        builder.ToTable("Documents", static table => table.HasCheckConstraint("CK_Documents_TransactionOrRenewal",
            "(\"TransactionId\" IS NULL) <> (\"RenewalId\" IS NULL)"));

        // Gone with its transaction, though only pending transactions are ever deleted, and they can't have documents
        builder.HasOne<BankTransaction>()
            .WithMany()
            .HasForeignKey(x => x.TransactionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Gone with its renewal. Deleting the renewal deletes its files first, this only backs that up
        builder.HasOne<Renewal>()
            .WithMany()
            .HasForeignKey(x => x.RenewalId)
            .OnDelete(DeleteBehavior.Cascade);

        // A file's name can say what was bought, so it's encrypted like a transaction's description, and the rest with
        // it
        builder.Property(x => x.Kind).Encrypted();
        builder.Property(x => x.FileName).Encrypted();
        builder.Property(x => x.FileType).Encrypted();
        builder.Property(x => x.Size).Encrypted();

        // What a receipt says is as private as the file, and when it was read only needs asking whether it's set
        builder.Property(x => x.Text).Encrypted();
        builder.Property(x => x.TextReadAt).Encrypted();
    }
}
