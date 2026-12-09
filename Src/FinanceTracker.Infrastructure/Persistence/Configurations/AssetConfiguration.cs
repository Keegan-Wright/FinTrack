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

        // What it is and what it's worth, encrypted like a debt's amounts
        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Kind).Encrypted();
        builder.Ignore(x => x.Latest);
        builder.Ignore(x => x.ValuedFrom);
        builder.Ignore(x => x.UpdateDueOn);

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
