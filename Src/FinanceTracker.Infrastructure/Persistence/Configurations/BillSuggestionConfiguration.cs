using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="BillSuggestion"/> to its table.
/// </summary>
internal sealed class BillSuggestionConfiguration : AggregateRootConfiguration<BillSuggestion>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<BillSuggestion> builder)
    {
        builder.ToTable("BillSuggestions");

        builder.Property(x => x.IsDismissed).Encrypted();

        // The payee is who the user pays, so it's encrypted like a bill's. Suggestions are few per user, so they're
        // compared once decrypted
        builder.Property(x => x.Key).Encrypted();
        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Frequency).Encrypted();
        builder.Property(x => x.Amount).Encrypted();
        builder.Property(x => x.FirstPaidOn).Encrypted();
        builder.Property(x => x.LastPaidOn).Encrypted();
        builder.PrimitiveCollection(x => x.PaymentIds).HasField("_paymentIds");

        // Goes with its account, like the account's bills
        builder.HasOne<BankAccount>()
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
