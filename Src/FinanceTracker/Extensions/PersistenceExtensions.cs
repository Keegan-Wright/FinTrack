using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Caching;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.HouseholdMembers;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Extensions;

/// <summary>
/// Sets up the database.
/// </summary>
public static class PersistenceExtensions
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// The Postgres database and the keyring its encrypted columns use.
        /// </summary>
        public WebApplicationBuilder AddFinTrackPersistence()
        {
            builder.Services.AddDbContextFactory<FinanceTrackerContext>((serviceProvider, options) =>
            {
                // Every save moves its users' data versions on, so their cached results are dropped
                options.AddInterceptors(
                    new UserDataVersionInterceptor(serviceProvider.GetRequiredService<IUserDataVersions>()));

                options.UseNpgsql(builder.Configuration.GetFinTrackDatabaseConnectionString(),
                    npgsqlDbContextOptionsBuilder =>
                    {
                        npgsqlDbContextOptionsBuilder.MigrationsAssembly("FinanceTracker.Infrastructure.Migrations");
                        npgsqlDbContextOptionsBuilder.EnableRetryOnFailure();
                        npgsqlDbContextOptionsBuilder.CommandTimeout(FinanceTrackerContext.CommandTimeoutSeconds);
                    });
            });

            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            EncryptionConfiguration encryptionConfig = EncryptionConfiguration.Parse(
                builder.Configuration.GetValue<string>(FinTrackEnvironment.EncryptionKeys)
                ?? throw new InvalidOperationException($"{FinTrackEnvironment.EncryptionKeys} isn't configured."),
                builder.Configuration.GetValue<int>(FinTrackEnvironment.EncryptionCurrentKeyId));

            builder.Services.AddSingleton(encryptionConfig);

            builder.Services.AddSingleton(DocumentStorageSettings.From(
                builder.Configuration.GetValue<string>(FinTrackEnvironment.DocumentsPath)));

            return builder;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Applies pending migrations before the app serves requests.
        /// </summary>
        public async Task MigrateDatabaseAsync()
        {
            await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

            await using (FinanceTrackerContext db = await scope.ServiceProvider

                             .GetRequiredService<IDbContextFactory<FinanceTrackerContext>>()
                             .CreateDbContextAsync())
            {
                await db.Database.MigrateAsync();
            }

        }

        /// <summary>
        /// Adds every user registered before households counted them to their own household, see
        /// <see cref="ISelfHouseholdMembers"/>. Done here rather than in a migration, as names are encrypted.
        /// </summary>
        public async Task EnsureSelfHouseholdMembersAsync()
        {
            await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

            await scope.ServiceProvider.GetRequiredService<ISelfHouseholdMembers>()
                .EnsureForEveryoneAsync(CancellationToken.None);
        }

        /// <summary>
        /// Re-encrypts anything still under an older key with every <see cref="IEncryptionKeyRotator"/> registered,
        /// the app's tables, documents' files and any module's tables. Run once every migration has, the modules'
        /// included.
        /// </summary>
        public async Task RotateEncryptionKeysAsync()
        {
            await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

            foreach (IEncryptionKeyRotator rotator in scope.ServiceProvider.GetServices<IEncryptionKeyRotator>())
            {
                await rotator.RotateAsync(CancellationToken.None);
            }
        }
    }
}
