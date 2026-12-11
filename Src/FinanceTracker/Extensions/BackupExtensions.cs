using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;

namespace FinanceTracker.Extensions;

/// <summary>
/// Sets up scheduled backups, off unless their folder is configured.
/// </summary>
public static class BackupExtensions
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// Where scheduled backups go, and when that's set, the backup key ring and what uses it. Startup stops with a
        /// clear message when the folder is set without the key ring.
        /// </summary>
        public WebApplicationBuilder AddFinTrackBackups()
        {
            BackupStorageSettings storageSettings =
                BackupStorageSettings.From(builder.Configuration.GetValue<string>(FinTrackEnvironment.BackupPath));
            builder.Services.AddSingleton(storageSettings);

            if (!storageSettings.IsEnabled)
            {
                return builder;
            }

            string keys = builder.Configuration.GetValue<string>(FinTrackEnvironment.BackupEncryptionKeys)
                          ?? throw new InvalidOperationException(
                              $"{FinTrackEnvironment.BackupPath} is set, so {FinTrackEnvironment.BackupEncryptionKeys} " +
                              "is needed too. It's the backup key ring, made like the encryption keys.");

            BackupKeyring keyring = new(EncryptionConfiguration.Parse(keys,
                builder.Configuration.GetValue<int>(FinTrackEnvironment.BackupEncryptionCurrentKeyId)));

            builder.Services.AddSingleton(keyring);
            builder.Services.AddSingleton<IBackupPasswordProtector, BackupPasswordProtector>();
            builder.Services.AddSingleton<IBackupPasswordStore, BackupPasswordStore>();
            builder.Services.AddSingleton<IEncryptionKeyRotator, BackupPasswordKeyRotator>();

            return builder;
        }
    }
}
