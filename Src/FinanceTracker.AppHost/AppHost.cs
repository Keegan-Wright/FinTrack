using System.Security.Cryptography;
using Aspire.Hosting.Dotnet;
using FinanceTracker.AppHost.ServiceDefaults;
#if FINTRACK_AI
using FinanceTracker.AppHost.Ollama;
#endif
using Microsoft.Extensions.Configuration;

#pragma warning disable ASPIRECOMPUTE003
#pragma warning disable ASPIREPIPELINES003

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);


IResourceBuilder<ContainerRegistryResource> registry = builder.AddContainerRegistry(
    "docker-hub",
    "docker.io",
    "keeganwright12"
);

builder.AddDockerComposeEnvironment("fintrack");


// Required, FinTrack doesn't start until they're set. When one is missing the dashboard asks for it, and can save it
// to user secrets. Scripts/setup-aspire.sh sets them all in one go
IResourceBuilder<ParameterResource> encryptionKeys =
    builder.AddParameterFromConfiguration("FinTrack-Encryption-Keys", "Encryption:Keys", secret: true)
        .WithDescription("""
            The column key ring, `id:key` pairs separated by `;`, each key 32 random bytes in base64. A new one is
            filled in. **Keep it safe:** data saved under it can't be read without it.
            """, enableMarkdown: true)
        .WithCustomInput(KeyRingInput);
IResourceBuilder<ParameterResource> encryptionCurrentKeyId =
    builder.AddParameterFromConfiguration("FinTrack-Encryption-Current-Key-Id", "Encryption:CurrentKeyId")
        .WithDescription("The key ring's id new values are encrypted with, e.g. 1.");

IResourceBuilder<ParameterResource> openBankingAuthUrl =
    builder.AddParameterFromConfiguration("OpenBanking-Auth-Url", "OpenBanking:TrueLayer:BaseAuthUrl")
        .WithDescription("TrueLayer's auth address. Scripts/truelayer-env.sh sets it for live or sandbox.");
IResourceBuilder<ParameterResource> openBankingDataUrl =
    builder.AddParameterFromConfiguration("OpenBanking-Data-Url", "OpenBanking:TrueLayer:BaseDataUrl")
        .WithDescription("TrueLayer's data API address. Scripts/truelayer-env.sh sets it for live or sandbox.");
IResourceBuilder<ParameterResource> openBankingAuthRedirectUrl =
    builder.AddParameterFromConfiguration("OpenBanking-Auth-Redirect-Url", "OpenBanking:TrueLayer:AuthRedirectUrl")
        .WithDescription("Where TrueLayer sends people back to after connecting a bank.");
IResourceBuilder<ParameterResource> openBankingClientId =
    builder.AddParameterFromConfiguration("OpenBanking-Client-Id", "OpenBanking:TrueLayer:ClientId")
        .WithDescription("Your TrueLayer app's client id, from [TrueLayer's console](https://console.truelayer.com).",
            enableMarkdown: true);
IResourceBuilder<ParameterResource> openBankingClientSecret =
    builder.AddParameterFromConfiguration("OpenBanking-Client-Secret", "OpenBanking:TrueLayer:ClientSecret",
            secret: true)
        .WithDescription(
            "Your TrueLayer app's client secret, from [TrueLayer's console](https://console.truelayer.com).",
            enableMarkdown: true);
IResourceBuilder<ParameterResource> openBankingPublicIpAddress =
    builder.AddParameterFromConfiguration("OpenBanking-Public-IP-Address", "OpenBanking:TrueLayer:PublicIpAddress")
        .WithDescription("This machine's public IP address, which TrueLayer's API asks for.");


// A fixed port while running locally, so database tools keep their connection between runs. Empty for a free port,
// e.g. for the tests
int? postgresPort = builder.ExecutionContext.IsRunMode ? builder.Configuration.GetValue<int?>("Postgres:Port") : null;
IResourceBuilder<PostgresServerResource> postgres = builder.AddPostgres(FinTrackResources.Postgres, port: postgresPort)
    // Counts each statement's runs and time, as the compose file's does, read by the session benchmark
    .WithArgs("-c", "shared_preload_libraries=pg_stat_statements")
    .WithDataVolume(isReadOnly: false)
    .PublishAsDockerComposeService((resource, service) => { service.Restart = "unless-stopped"; });


IResourceBuilder<PostgresDatabaseResource> postgresDb = postgres.AddDatabase(FinTrackResources.Database);


IResourceBuilder<DotnetProjectResource> finTrack = builder.AddDotnetProject(FinTrackResources.Web ,"../FinanceTracker/")
    .WithEnvironment(FinTrackEnvironment.EncryptionKeys, encryptionKeys)
    .WithEnvironment(FinTrackEnvironment.EncryptionCurrentKeyId, encryptionCurrentKeyId)
    .WithEnvironment(FinTrackEnvironment.TrueLayerBaseAuthUrl, openBankingAuthUrl)
    .WithEnvironment(FinTrackEnvironment.TrueLayerBaseDataUrl, openBankingDataUrl)
    .WithEnvironment(FinTrackEnvironment.TrueLayerAuthRedirectUrl, openBankingAuthRedirectUrl)
    .WithEnvironment(FinTrackEnvironment.TrueLayerClientId, openBankingClientId)
    .WithEnvironment(FinTrackEnvironment.TrueLayerClientSecret, openBankingClientSecret)
    .WithEnvironment(FinTrackEnvironment.PublicIpAddress, openBankingPublicIpAddress)
    .WithEnvironment(FinTrackEnvironment.Culture, "en-GB")
    .WithEnvironment(FinTrackEnvironment.WebhookAllowPrivate, true.ToString())
    .WithReference(postgresDb)
    .WaitFor(postgresDb)
    .PublishAsDockerComposeService((resource, service) => { service.Restart = "unless-stopped"; })
    .WithContainerRegistry(registry)
    .WithRemoteImageTag("v0.0.1");

// Emails go to a mail catcher while developing, see its page from the dashboard. Only when running, a published
// FinTrack is given its own mail server through the SMTP_* settings, or sends none
if (builder.ExecutionContext.IsRunMode)
{
    IResourceBuilder<MailPitContainerResource> mail = builder.AddMailPit(FinTrackResources.Mail);
    finTrack
        .WithEnvironment(FinTrackEnvironment.SmtpHost, mail.Resource.Host)
        .WithEnvironment(FinTrackEnvironment.SmtpPort, mail.Resource.Port)
        // Plain SMTP, the catcher runs on this machine
        .WithEnvironment(FinTrackEnvironment.SmtpSecurity, "None")
        .WithEnvironment(FinTrackEnvironment.SmtpFrom, "FinTrack <fintrack@localhost>")
        .WithEnvironment(FinTrackEnvironment.PublicUrl, finTrack.GetEndpoint("https"))
        .WaitFor(mail);
}

// Scheduled backups are optional, only wired up when a folder for them is configured, with their key ring beside it,
// which is then asked for like the required values.
// FinTrack runs on this machine, so it needs PostgreSQL 18's client tools on the PATH to make them
if (!string.IsNullOrEmpty(builder.Configuration["Backups:Path"]))
{
    finTrack
        .WithEnvironment(FinTrackEnvironment.BackupPath,
            builder.AddParameterFromConfiguration("FinTrack-Backup-Path", "Backups:Path"))
        .WithEnvironment(FinTrackEnvironment.BackupEncryptionKeys,
            builder.AddParameterFromConfiguration("FinTrack-Backup-Encryption-Keys", "Backups:EncryptionKeys",
                    secret: true)
                .WithDescription("The backup key ring, made like the column one. A new one is filled in.")
                .WithCustomInput(KeyRingInput))
        .WithEnvironment(FinTrackEnvironment.BackupEncryptionCurrentKeyId,
            builder.AddParameterFromConfiguration("FinTrack-Backup-Encryption-Current-Key-Id", "Backups:CurrentKeyId")
                .WithDescription("The backup key ring's id new values are encrypted with, e.g. 1."));
}

// Enable Banking is optional, only wired up when an application id is configured. Its other values are then asked for
// like the required ones
if (!string.IsNullOrEmpty(builder.Configuration["OpenBanking:EnableBanking:ApplicationId"]))
{
    finTrack
        .WithEnvironment(FinTrackEnvironment.EnableBankingApplicationId,
            builder.AddParameterFromConfiguration("EnableBanking-Application-Id",
                "OpenBanking:EnableBanking:ApplicationId"))
        .WithEnvironment(FinTrackEnvironment.EnableBankingPrivateKeyPath,
            builder.AddParameterFromConfiguration("EnableBanking-Private-Key-Path",
                    "OpenBanking:EnableBanking:PrivateKeyPath")
                .WithDescription("The path to the private key your registered Enable Banking certificate is for."))
        .WithEnvironment(FinTrackEnvironment.EnableBankingAuthRedirectUrl,
            builder.AddParameterFromConfiguration("EnableBanking-Auth-Redirect-Url",
                    "OpenBanking:EnableBanking:AuthRedirectUrl")
                .WithDescription("Where Enable Banking sends people back to after connecting a bank."));

    if (!string.IsNullOrEmpty(builder.Configuration["OpenBanking:EnableBanking:Countries"]))
    {
        finTrack.WithEnvironment(FinTrackEnvironment.EnableBankingCountries,
            builder.Configuration["OpenBanking:EnableBanking:Countries"]);
    }
}

// Plaid is optional, only wired up when a client id is configured. Its other values are then asked for like the
// required ones
if (!string.IsNullOrEmpty(builder.Configuration["OpenBanking:Plaid:ClientId"]))
{
    finTrack
        .WithEnvironment(FinTrackEnvironment.PlaidBaseUrl,
            builder.AddParameterFromConfiguration("Plaid-Base-Url", "OpenBanking:Plaid:BaseUrl")
                .WithDescription("Plaid's API, https://sandbox.plaid.com or https://production.plaid.com."))
        .WithEnvironment(FinTrackEnvironment.PlaidClientId,
            builder.AddParameterFromConfiguration("Plaid-Client-Id", "OpenBanking:Plaid:ClientId"))
        .WithEnvironment(FinTrackEnvironment.PlaidSecret,
            builder.AddParameterFromConfiguration("Plaid-Secret", "OpenBanking:Plaid:Secret", secret: true)
                .WithDescription("Your Plaid secret for that address, from [Plaid's dashboard]" +
                    "(https://dashboard.plaid.com/developers/keys).", enableMarkdown: true))
        .WithEnvironment(FinTrackEnvironment.PlaidAuthRedirectUrl,
            builder.AddParameterFromConfiguration("Plaid-Auth-Redirect-Url", "OpenBanking:Plaid:AuthRedirectUrl")
                .WithDescription("Where Plaid sends people back to after connecting a bank."))
        .WithEnvironment(FinTrackEnvironment.PlaidCountries,
            builder.AddParameterFromConfiguration("Plaid-Countries", "OpenBanking:Plaid:Countries")
                .WithDescription("The countries to offer banks from, e.g. US,CA."));
}

#if FINTRACK_AI
// Ollama for the AI module, on this machine's GPU when it has one
finTrack.WithOllama(builder);
#endif

// OIDC sign in is optional, it's only wired up when an authority is configured. Its other values are then asked for
// like the required ones
if (!string.IsNullOrEmpty(builder.Configuration["OIDC:Authority"]))
{
    finTrack
        .WithEnvironment(FinTrackEnvironment.OidcAuthority,
            builder.AddParameterFromConfiguration("Oidc-Authority", "OIDC:Authority"))
        .WithEnvironment(FinTrackEnvironment.OidcClientId,
            builder.AddParameterFromConfiguration("Oidc-ClientId", "OIDC:ClientId")
                .WithDescription("FinTrack's client id at the single sign-on provider."))
        .WithEnvironment(FinTrackEnvironment.OidcClientSecret,
            builder.AddParameterFromConfiguration("Oidc-ClientSecret", "OIDC:ClientSecret", secret: true)
                .WithDescription("FinTrack's client secret at the single sign-on provider."));
}


await builder.Build().RunAsync();

// A key ring's input, filled in with a new one-key ring the developer can accept
static InteractionInput KeyRingInput(ParameterResource parameter) => new()
{
    Name = parameter.Name,
    Label = parameter.Name,
    InputType = InputType.SecretText,
    Value = $"1:{Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))}",
    Description = parameter.Description,
    EnableDescriptionMarkdown = parameter.EnableDescriptionMarkdown
};
