using FinanceTracker.Domain.OpenBanking.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="BankAccountLink"/> to its table.
/// </summary>
internal sealed class BankAccountLinkConfiguration : IEntityTypeConfiguration<BankAccountLink>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<BankAccountLink> builder)
    {
        builder.ToTable("BankAccountLinks");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property<Guid>("AccountId");

        // The aggregator's ids, plain like the account's always were, as they say nothing about the user
        builder.Property(x => x.Aggregator).HasConversion<string>();

        // An account has one id with each aggregator
        builder.HasIndex("AccountId", nameof(BankAccountLink.Aggregator)).IsUnique();
    }
}
