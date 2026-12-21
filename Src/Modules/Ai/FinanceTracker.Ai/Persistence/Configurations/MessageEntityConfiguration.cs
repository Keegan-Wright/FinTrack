using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Ai.Persistence.Configurations;

/// <summary>
/// Maps <see cref="MessageEntity"/> to its table.
/// </summary>
internal sealed class MessageEntityConfiguration : IEntityTypeConfiguration<MessageEntity>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<MessageEntity> builder)
    {
        builder.ToTable("Messages");

        builder.HasKey(x => new { x.UserId, x.ConversationId, x.Position });

        builder.HasOne<ConversationEntity>()
            .WithMany()
            .HasForeignKey(x => new { x.UserId, x.ConversationId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(x => x.Content).Encrypted();
        builder.Property(x => x.Provider).Encrypted();
        builder.Property(x => x.Model).Encrypted();
        builder.Property(x => x.State).Encrypted();
        builder.Property(x => x.DurationMilliseconds).Encrypted();
        builder.Property(x => x.TokensRead).Encrypted();
        builder.Property(x => x.TokensWritten).Encrypted();
    }
}
