using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Ai.Persistence.Configurations;

/// <summary>
/// Maps <see cref="ConversationEntity"/> to its table.
/// </summary>
internal sealed class ConversationEntityConfiguration : IEntityTypeConfiguration<ConversationEntity>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ConversationEntity> builder)
    {
        builder.ToTable("Conversations");

        builder.HasKey(x => new { x.UserId, x.Id });
        builder.Property(x => x.Title).Encrypted();
        builder.HasIndex(x => new { x.UserId, x.UpdatedAt });
    }
}
