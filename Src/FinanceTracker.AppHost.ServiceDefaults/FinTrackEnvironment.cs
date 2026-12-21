namespace FinanceTracker.AppHost.ServiceDefaults;

/// <summary>
/// Environment variables the AppHost sets on the web app, and the web app reads back as configuration.
/// </summary>
public static class FinTrackEnvironment
{
    /// <summary>
    /// The culture dates and money are shown in, e.g. <c>en-GB</c>.
    /// </summary>
    public const string Culture = "APP_CULTURE";

    /// <summary>
    /// The keyring, <c>id:base64key</c> pairs separated by <c>;</c>.
    /// </summary>
    public const string EncryptionKeys = "ENCRYPTION_KEYS";

    /// <summary>
    /// The keyring id new values are encrypted with.
    /// </summary>
    public const string EncryptionCurrentKeyId = "ENCRYPTION_CURRENT_KEY_ID";

    /// <summary>
    /// TrueLayer's sign in address, where users connect their banks.
    /// </summary>
    public const string TrueLayerBaseAuthUrl = "OPEN_BANKING_TRUELAYER_BASE_AUTH_URL";
    /// <summary>
    /// TrueLayer's data API address.
    /// </summary>
    public const string TrueLayerBaseDataUrl = "OPEN_BANKING_TRUELAYER_BASE_DATA_URL";
    /// <summary>
    /// Where TrueLayer sends the user back to once they've connected a bank.
    /// </summary>
    public const string TrueLayerAuthRedirectUrl = "OPEN_BANKING_TRUELAYER_AUTH_REDIRECT_URL";
    /// <summary>
    /// FinTrack's client id at TrueLayer.
    /// </summary>
    public const string TrueLayerClientId = "OPEN_BANKING_TRUELAYER_CLIENT_ID";
    /// <summary>
    /// FinTrack's client secret at TrueLayer.
    /// </summary>
    public const string TrueLayerClientSecret = "OPEN_BANKING_TRUELAYER_CLIENT_SECRET";
    /// <summary>
    /// The address sent to TrueLayer as the user's, in the <c>x-PSU-IP</c> header.
    /// </summary>
    public const string PublicIpAddress = "OPEN_BANKING_PUBLIC_IP_ADDRESS";

    /// <summary>
    /// FinTrack's application id at Enable Banking. Enable Banking is offered once it, the private key and the
    /// redirect address are all set.
    /// </summary>
    public const string EnableBankingApplicationId = "OPEN_BANKING_ENABLE_BANKING_APPLICATION_ID";
    /// <summary>
    /// The path to the PEM private key the application's registered certificate is for.
    /// </summary>
    public const string EnableBankingPrivateKeyPath = "OPEN_BANKING_ENABLE_BANKING_PRIVATE_KEY_PATH";
    /// <summary>
    /// Where Enable Banking sends the user back to once they've connected a bank.
    /// </summary>
    public const string EnableBankingAuthRedirectUrl = "OPEN_BANKING_ENABLE_BANKING_AUTH_REDIRECT_URL";
    /// <summary>
    /// The countries to offer Enable Banking's banks from, ISO codes separated by commas, e.g. <c>FI,SE</c>. Every
    /// country it covers when not set.
    /// </summary>
    public const string EnableBankingCountries = "OPEN_BANKING_ENABLE_BANKING_COUNTRIES";

    /// <summary>
    /// Plaid's API address, e.g. <c>https://sandbox.plaid.com</c> or <c>https://production.plaid.com</c>.
    /// </summary>
    public const string PlaidBaseUrl = "OPEN_BANKING_PLAID_BASE_URL";
    /// <summary>
    /// FinTrack's client id at Plaid. Plaid is offered once it, the address, the secret, the redirect address and the
    /// countries are all set.
    /// </summary>
    public const string PlaidClientId = "OPEN_BANKING_PLAID_CLIENT_ID";
    /// <summary>
    /// FinTrack's secret at Plaid, the one for <see cref="PlaidBaseUrl"/>'s environment.
    /// </summary>
    public const string PlaidSecret = "OPEN_BANKING_PLAID_SECRET";
    /// <summary>
    /// Where Plaid sends the user back to once they've connected a bank.
    /// </summary>
    public const string PlaidAuthRedirectUrl = "OPEN_BANKING_PLAID_AUTH_REDIRECT_URL";
    /// <summary>
    /// The countries Plaid offers banks from, ISO codes separated by commas, e.g. <c>US,CA</c>.
    /// </summary>
    public const string PlaidCountries = "OPEN_BANKING_PLAID_COUNTRIES";

    /// <summary>
    /// <c>true</c> to let a request move the app's clock with the <see cref="TestClock.Cookie"/> cookie, so the
    /// integration tests can see what a day like the 1st of a month or a pay day looks like. Only the integration
    /// tests set it, never the AppHost.
    /// </summary>
    public const string TestClock = "FINTRACK_TEST_CLOCK";

    /// <summary>
    /// The app's address as people reach it, e.g. <c>https://fintrack.example.com</c>, for links in emails. Emails
    /// say to open FinTrack instead of linking when it isn't set.
    /// </summary>
    public const string PublicUrl = "FINTRACK_PUBLIC_URL";

    /// <summary>
    /// The mail server notification (and later account) emails go through. Email is off when it isn't set.
    /// </summary>
    public const string SmtpHost = "SMTP_HOST";

    /// <summary>
    /// The mail server's port, 587 when not set.
    /// </summary>
    public const string SmtpPort = "SMTP_PORT";

    /// <summary>
    /// How the connection to the mail server is secured. <c>StartTls</c>, <c>SslOnConnect</c>, <c>Auto</c> (the
    /// default, chosen from the port) or <c>None</c>.
    /// </summary>
    public const string SmtpSecurity = "SMTP_SECURITY";

    /// <summary>
    /// Who to sign in to the mail server as, none when not set.
    /// </summary>
    public const string SmtpUsername = "SMTP_USERNAME";

    /// <summary>
    /// The password for <see cref="SmtpUsername"/>.
    /// </summary>
    public const string SmtpPassword = "SMTP_PASSWORD";

    /// <summary>
    /// Who emails come from, e.g. <c>fintrack@example.com</c>.
    /// </summary>
    public const string SmtpFrom = "SMTP_FROM";

    /// <summary>
    /// Whether users' webhooks may go to private network addresses, e.g. Home Assistant at home. When off, a webhook
    /// can only reach the public internet, as any user can type one in.
    /// </summary>
    public const string WebhookAllowPrivate = "WEBHOOK_ALLOW_PRIVATE";

    /// <summary>
    /// <c>false</c> to turn off signing in, registering and resetting passwords with a username and password, leaving
    /// single sign-on, which then has to be set up. On when not set.
    /// </summary>
    public const string PasswordSignIn = "PASSWORD_SIGN_IN";

    /// <summary>
    /// How many times a minute one address may post a sign in, register or password reset form, 10 when not set.
    /// </summary>
    public const string SignInsPerMinute = "RATE_LIMIT_SIGN_INS_PER_MINUTE";

    /// <summary>
    /// How many people one user may invite to share an hour, 20 when not set.
    /// </summary>
    public const string InvitesPerHour = "RATE_LIMIT_INVITES_PER_HOUR";

    /// <summary>
    /// How many API tokens may be refused from one address an hour before tokens from it aren't looked at, 30 when
    /// not set.
    /// </summary>
    public const string TokenFailuresPerHour = "RATE_LIMIT_TOKEN_FAILURES_PER_HOUR";

    /// <summary>
    /// The reverse proxies in front of the app, addresses or networks comma separated, e.g. <c>172.18.0.0/16</c>.
    /// Their forwarded headers give the client's address and whether it came over HTTPS. Not set, none are read.
    /// </summary>
    public const string TrustedProxies = "TRUSTED_PROXIES";

    /// <summary>
    /// The single sign-on provider's address, e.g. Authelia. Single sign-on is off when it isn't set.
    /// </summary>
    public const string OidcAuthority = "OIDC_Authority";
    /// <summary>
    /// FinTrack's client id at the single sign-on provider.
    /// </summary>
    public const string OidcClientId = "OIDC_ClientId";
    /// <summary>
    /// FinTrack's client secret at the single sign-on provider.
    /// </summary>
    public const string OidcClientSecret = "OIDC_ClientSecret";

    /// <summary>
    /// <c>true</c> to let the OIDC authority be plain http, for the integration tests' stand in provider. Off, the
    /// default, its settings and keys are only read over https. Only the integration tests set it, never the AppHost.
    /// </summary>
    public const string OidcAllowHttp = "OIDC_AllowHttp";

    /// <summary>
    /// The folder documents' files are kept in, encrypted. The image sets it to <c>/documents</c>, a volume in the
    /// compose file. Unset, a <c>FinTrack/documents</c> folder in the user's local app data, for running from an IDE.
    /// </summary>
    public const string DocumentsPath = "DOCUMENTS_PATH";

    /// <summary>
    /// The folder scheduled backups are written to. Unset, scheduled backups are off and their settings don't show.
    /// </summary>
    public const string BackupPath = "BACKUP_PATH";

    /// <summary>
    /// The backup key ring, <c>id:base64key</c> pairs separated by <c>;</c> as <see cref="EncryptionKeys"/> are. It
    /// encrypts the stored backup password and nothing else. Needed when <see cref="BackupPath"/> is set.
    /// </summary>
    public const string BackupEncryptionKeys = "BACKUP_ENCRYPTION_KEYS";

    /// <summary>
    /// The backup key ring's id new values are encrypted with.
    /// </summary>
    public const string BackupEncryptionCurrentKeyId = "BACKUP_ENCRYPTION_CURRENT_KEY_ID";
}
