using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="BankConnection"/> to its table.
/// </summary>
internal sealed class BankConnectionConfiguration : AggregateRootConfiguration<BankConnection>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<BankConnection> builder)
    {
        builder.ToTable("BankConnections");

        builder.Property(x => x.Name).Encrypted();
        // Through the property, so a logo read back as nothing is written back as empty, never null
        builder.Property(x => x.Logo).HasField("_logo").UsePropertyAccessMode(PropertyAccessMode.Property).Encrypted();

        builder.Property(x => x.SyncPaused).Encrypted();

        // Not personal, so left plain. Connections made before there was a choice sync through TrueLayer
        builder.Property(x => x.SyncsThrough).HasConversion<string>().HasDefaultValue(BankAggregator.TrueLayer);

        builder.HasMany(x => x.Authorisations)
            .WithOne()
            .HasForeignKey("ConnectionId")
            .OnDelete(DeleteBehavior.Cascade);

        // Its consent is theirs, so they come with it. Their tokens don't, see the remarks on BankConnection
        builder.Navigation(x => x.Authorisations).HasField("_authorisations").AutoInclude();

        builder.Ignore(x => x.Syncing);
        builder.Ignore(x => x.ConsentExpiresAt);
    }
}
