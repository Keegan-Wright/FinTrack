using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Ai.Persistence.Configurations;

/// <summary>
/// Maps <see cref="AiAllowedModel"/> to its table.
/// </summary>
internal sealed class AiAllowedModelConfiguration : IEntityTypeConfiguration<AiAllowedModel>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<AiAllowedModel> builder)
    {
        builder.ToTable("AllowedModels");

        builder.HasKey(x => x.Name);
        builder.Property(x => x.Name).HasMaxLength(AiAllowedModel.NameMaxLength);
    }
}
