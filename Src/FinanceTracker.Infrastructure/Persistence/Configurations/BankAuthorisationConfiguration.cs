using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="BankAuthorisation"/> to its table.
/// </summary>
internal sealed class BankAuthorisationConfiguration : IEntityTypeConfiguration<BankAuthorisation>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<BankAuthorisation> builder)
    {
        builder.ToTable("BankAuthorisations");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property<Guid>("ConnectionId");

        builder.Property(x => x.ExternalProviderId).Encrypted();
        builder.Property(x => x.AccessCode).Encrypted();
        builder.Property(x => x.Scopes).HasField("_scopes").Encrypted();

        // Not personal, so left plain
        builder.Property(x => x.Aggregator).HasConversion<string>();

        // Found by the bank when the user connects it again
        builder.HasBlindIndex(x => x.ExternalProviderId);

        // A bank is authorised once through each aggregator
        builder.HasIndex("ConnectionId", nameof(BankAuthorisation.Aggregator)).IsUnique();

        builder.HasMany(x => x.AccessTokens)
            .WithOne()
            .HasForeignKey("AuthorisationId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.AccessTokens).HasField("_accessTokens");

        builder.Ignore(x => x.ActiveToken);
    }
}
