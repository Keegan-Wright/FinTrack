using FinanceTracker.Infrastructure.Backups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="StoredBackupHealth"/> to its table.
/// </summary>
internal sealed class StoredBackupHealthConfiguration : IEntityTypeConfiguration<StoredBackupHealth>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<StoredBackupHealth> builder)
    {
        builder.ToTable("BackupHealth");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Problem).HasMaxLength(2000);
        builder.Property(x => x.CheckedBackup).HasMaxLength(100);
    }
}
