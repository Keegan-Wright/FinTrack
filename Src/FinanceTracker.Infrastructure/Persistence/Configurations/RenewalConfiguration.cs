using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Renewal"/> to its table.
/// </summary>
internal sealed class RenewalConfiguration : AggregateRootConfiguration<Renewal>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Renewal> builder)
    {
        builder.ToTable("Renewals");
        builder.BelongsToHouseholdMember();

        // Who it's with and its reference say a lot about the user, so all of it is encrypted, as an asset is
        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Kind).Encrypted();
        builder.Property(x => x.Provider).Encrypted();
        builder.Property(x => x.Reference).Encrypted();
        builder.Property(x => x.Notes).Encrypted();
        builder.Property(x => x.RenewsOn).Encrypted();
        builder.Property(x => x.RenewEveryMonths).Encrypted();
        builder.Property(x => x.RemindDaysBefore).Encrypted();
        builder.Ignore(x => x.RemindFrom);

        builder.ComplexJsonCollection(x => x.History, history =>
        {
            history.Property(x => x.Due).Encrypted();
            history.Property(x => x.RenewedOn).Encrypted();
        });

        // Outlives the bill or asset it's linked to. Deleting either unlinks it first, so its integrity tag is made
        // again, this only backs that up
        builder.HasOne<Bill>()
            .WithMany()
            .HasForeignKey(x => x.BillId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Asset>()
            .WithMany()
            .HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
