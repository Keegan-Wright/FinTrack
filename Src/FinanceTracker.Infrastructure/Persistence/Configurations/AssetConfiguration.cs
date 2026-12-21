using FinanceTracker.Domain.Assets;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Asset"/> to its table.
/// </summary>
internal sealed class AssetConfiguration : AggregateRootConfiguration<Asset>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("Assets");
        builder.BelongsToHouseholdMember();

        // What it is and what it's worth, encrypted like a debt's amounts
        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Kind).Encrypted();
        builder.Ignore(x => x.Latest);
        builder.Ignore(x => x.ValuedFrom);
        builder.Ignore(x => x.UpdateDueOn);
        builder.Property(x => x.OwnedSince).Encrypted();
        builder.Property(x => x.AddedEachMonth).Encrypted();

        // Whether it's an ISA, and what was paid in from elsewhere each tax year, encrypted like its values
        builder.Property(x => x.IsaChosen).Encrypted();
        builder.Ignore(x => x.IsIsa);

        builder.ComplexJsonCollection(x => x.IsaPaidElsewhere, paid =>
        {
            paid.Property(x => x.StartYear).Encrypted();
            paid.Property(x => x.Amount).Encrypted();
        });

        builder.ComplexJsonCollection(x => x.Values, values =>
        {
            values.Property(x => x.On).Encrypted();
            values.Property(x => x.Value).Encrypted();
        });

        // One asset per name for each user in any case, see NameCheck
        string nameKey = builder.HasNameBlindIndex(x => x.Name);
        builder.HasIndex(nameof(Asset.UserId), nameKey).IsUnique();
    }
}
