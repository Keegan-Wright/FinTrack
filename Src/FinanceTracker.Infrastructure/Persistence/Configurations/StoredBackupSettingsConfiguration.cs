using FinanceTracker.Infrastructure.Backups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="StoredBackupSettings"/> to its table.
/// </summary>
internal sealed class StoredBackupSettingsConfiguration : IEntityTypeConfiguration<StoredBackupSettings>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<StoredBackupSettings> builder)
    {
        builder.ToTable("BackupSettings");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        // Encrypted and tagged under the backup key ring, not the column keys
        builder.Property(x => x.Password).IsRequired();
        builder.Property(x => x.Tag).IsRequired();
    }
}
