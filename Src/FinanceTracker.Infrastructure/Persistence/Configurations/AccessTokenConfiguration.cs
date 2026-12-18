using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="AccessToken"/> to its table.
/// </summary>
internal sealed class AccessTokenConfiguration : IEntityTypeConfiguration<AccessToken>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<AccessToken> builder)
    {
        builder.ToTable("AccessTokens");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property<Guid>("AuthorisationId");

        builder.Property(x => x.Token).Encrypted();
        builder.Property(x => x.RefreshToken).Encrypted();

        // At most one active token per authorisation
        builder.HasIndex("AuthorisationId")
            .IsUnique()
            .HasFilter($"\"{nameof(AccessToken.RevokedAt)}\" IS NULL");
    }
}
