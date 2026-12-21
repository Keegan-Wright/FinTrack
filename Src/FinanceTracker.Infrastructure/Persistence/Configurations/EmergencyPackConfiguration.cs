using FinanceTracker.Domain.EmergencyPacks;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="EmergencyPack"/> to its table.
/// </summary>
internal sealed class EmergencyPackConfiguration : AggregateRootConfiguration<EmergencyPack>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<EmergencyPack> builder)
    {
        builder.ToTable("EmergencyPacks");

        // Who the user's solicitor is and where their will is kept are as private as it gets, so all encrypted
        builder.Property(x => x.Notes).Encrypted();
        builder.Property(x => x.LastMadeOn).Encrypted();
        builder.Ignore(x => x.RemindOn);

        builder.ComplexJsonCollection(x => x.Contacts, contacts =>
        {
            contacts.Property(x => x.Name).Encrypted();
            contacts.Property(x => x.Role).Encrypted();
            contacts.Property(x => x.Phone).Encrypted();
            contacts.Property(x => x.Email).Encrypted();
        });

        // One per user
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
