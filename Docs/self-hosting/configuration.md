# Configuration

Everything goes in the `.env` file next to the compose file. Some settings reach the app under a different name,
shown after "as".

## General

| Setting | Required | Description |
|---|---|---|
| `FINTRACK_VERSION` | Yes | The release to run, a tag from [Docker Hub](https://hub.docker.com/r/keeganwright12/fintrackweb/tags). Add `-ai` for the one with [AI](ai.md), e.g. `v0.5.0-ai`. |
| `FINTRACK_POSTGRES_PASSWORD` | Yes | The database password. |
| `APP_CULTURE` | No | How dates and money are shown, e.g. `en-GB`, and so FinTrack's currency. Money in other currencies isn't added into totals, see [Money in other currencies](../using/other-currencies.md). |
| `TZ` | No | The time zone, e.g. `Europe/London`. |
| `FINTRACK_PUBLIC_URL` | No | Your FinTrack address, e.g. `https://fintrack.example.com`, for links in emails, webhooks and AI clients' answers, and given to push services as who sends FinTrack's pushes. Passkeys belong to its domain, see [Passkeys and your domain](#passkeys-and-your-domain). |

### Passkeys and your domain

A passkey only works on the domain it was made for, here the domain in `FINTRACK_PUBLIC_URL`, or the address people
reach FinTrack on when it isn't set. Set it before anyone adds a passkey.

> [!WARNING]
> Changing the domain later stops every passkey working. People sign in with their password and add new ones.

Passkeys need HTTPS, as browsers only make them on secure sites. `localhost` is the one exception.

## Encryption

See [Encryption keys](encryption-keys.md).

| Setting | Required | Description |
|---|---|---|
| `FINTRACK_ENCRYPTION_KEYS`, as `ENCRYPTION_KEYS` | Yes | Your keys, as `id:key` pairs separated by `;`. |
| `FINTRACK_ENCRYPTION_CURRENT_KEY_ID`, as `ENCRYPTION_CURRENT_KEY_ID` | Yes | The key new values are encrypted with. |

## Documents

See [Documents](../using/documents.md). They're kept in the `FinTrack-Documents` volume, which needs backing up with the
database, see [Backups](backups-and-upgrades.md#backups).

| Setting | Required | Description |
|---|---|---|
| `DOCUMENTS_PATH` | No | The folder documents are kept in. The image sets it to `/documents`, where the compose file mounts the volume. Only change it with the volume. |

## Scheduled backups

Off unless `FINTRACK_BACKUP_PATH` is set, with the backup volume in the compose file uncommented.

| Setting | Required | Description |
|---|---|---|
| `FINTRACK_BACKUP_PATH`, as `BACKUP_PATH` | No | The folder scheduled backups are written to, e.g. `/backups`. Unset, they're off and their settings don't show. |
| `FINTRACK_BACKUP_ENCRYPTION_KEYS`, as `BACKUP_ENCRYPTION_KEYS` | With the path | The backup key ring, `id:key` pairs separated by `;`, made like your encryption keys. It only encrypts the saved backup password. |
| `FINTRACK_BACKUP_ENCRYPTION_CURRENT_KEY_ID`, as `BACKUP_ENCRYPTION_CURRENT_KEY_ID` | With the path | The backup key new values are encrypted with. |

## Bank connection

See [Your bank connection](open-banking.md).

Banks connect through TrueLayer, Enable Banking or both. Each is offered once all of its required settings are set.

| Setting | Required | Description |
|---|---|---|
| `OPENBANKING_AUTH_URL`, as `OPEN_BANKING_TRUELAYER_BASE_AUTH_URL` | For TrueLayer | TrueLayer's sign in address. |
| `OPENBANKING_DATA_URL`, as `OPEN_BANKING_TRUELAYER_BASE_DATA_URL` | For TrueLayer | TrueLayer's data API address. |
| `OPENBANKING_AUTH_REDIRECT_URL`, as `OPEN_BANKING_TRUELAYER_AUTH_REDIRECT_URL` | No | Where TrueLayer sends you after connecting a bank. FinTrack's Bank connections page at `FINTRACK_PUBLIC_URL` when not set, e.g. `https://fintrack.example.com/ProviderSetup`. |
| `OPENBANKING_CLIENT_ID`, as `OPEN_BANKING_TRUELAYER_CLIENT_ID` | For TrueLayer | Your TrueLayer client id. |
| `OPENBANKING_CLIENT_SECRET`, as `OPEN_BANKING_TRUELAYER_CLIENT_SECRET` | For TrueLayer | Your TrueLayer client secret. |
| `OPENBANKING_PUBLIC_IP_ADDRESS`, as `OPEN_BANKING_PUBLIC_IP_ADDRESS` | For TrueLayer | Your public IP address. |
| `ENABLEBANKING_APPLICATION_ID`, as `OPEN_BANKING_ENABLE_BANKING_APPLICATION_ID` | For Enable Banking | Your application's id, given when you register its certificate. |
| `ENABLEBANKING_PRIVATE_KEY_PATH`, as `OPEN_BANKING_ENABLE_BANKING_PRIVATE_KEY_PATH` | For Enable Banking | Where the private key for that certificate is. FinTrack won't start if it's set and can't be read. |
| `ENABLEBANKING_AUTH_REDIRECT_URL`, as `OPEN_BANKING_ENABLE_BANKING_AUTH_REDIRECT_URL` | No | Where Enable Banking sends you after connecting a bank. FinTrack's Bank connections page at `FINTRACK_PUBLIC_URL` when not set. It must be one of your application's redirect URLs. |
| `ENABLEBANKING_COUNTRIES`, as `OPEN_BANKING_ENABLE_BANKING_COUNTRIES` | No | The countries to offer banks from, e.g. `FI,SE`. Every country Enable Banking covers when not set. |
| `PLAID_BASE_URL`, as `OPEN_BANKING_PLAID_BASE_URL` | For Plaid | Plaid's API, `https://sandbox.plaid.com` for test banks or `https://production.plaid.com` for real ones. |
| `PLAID_CLIENT_ID`, as `OPEN_BANKING_PLAID_CLIENT_ID` | For Plaid | Your Plaid client id. |
| `PLAID_SECRET`, as `OPEN_BANKING_PLAID_SECRET` | For Plaid | Your Plaid secret for the address above. |
| `PLAID_AUTH_REDIRECT_URL`, as `OPEN_BANKING_PLAID_AUTH_REDIRECT_URL` | No | Where Plaid sends you after connecting a bank. FinTrack's Bank connections page at `FINTRACK_PUBLIC_URL` when not set. |
| `PLAID_COUNTRIES`, as `OPEN_BANKING_PLAID_COUNTRIES` | For Plaid | The countries to offer banks from, e.g. `US,CA`. |

## Email

See [Email](email.md).

| Setting | Required | Description |
|---|---|---|
| `SMTP_HOST` | For email | The mail server. Email is off without it. |
| `SMTP_FROM` | For email | The address emails come from. |
| `SMTP_PORT` | No | Defaults to 587. |
| `SMTP_SECURITY` | No | `Auto` (default), `StartTls`, `SslOnConnect` or `None`. |
| `SMTP_USERNAME` | No | The mail server login. |
| `SMTP_PASSWORD` | No | The mail server password. |

## Single sign-on

On when all three are set. See [Single sign-on](single-sign-on.md).

| Setting | Required | Description |
|---|---|---|
| `OIDC_AUTHORITY`, as `OIDC_Authority` | For SSO | Your provider's address. |
| `OIDC_CLIENT_ID`, as `OIDC_ClientId` | For SSO | FinTrack's client id. |
| `OIDC_CLIENT_SECRET`, as `OIDC_ClientSecret` | For SSO | FinTrack's client secret. |
| `PASSWORD_SIGN_IN` | No | `false` turns off username and password sign in, leaving only single sign-on. Defaults to `true`. |

## Network and limits

See [Reverse proxy](reverse-proxy.md).

| Setting | Required | Description |
|---|---|---|
| `FINTRACK_PROXY_NETWORK` | No | Your reverse proxy's Docker network. Defaults to `proxy-net`. |
| `TRUSTED_PROXIES` | Behind a proxy | Your proxy's addresses or networks, comma separated, e.g. `172.18.0.0/16`. |
| `WEBHOOK_ALLOW_PRIVATE` | No | `true` lets webhooks reach your local network, e.g. Home Assistant. Push notifications follow it too, which only matters if you run your own push service. Defaults to `false`. |
| `RATE_LIMIT_SIGN_INS_PER_MINUTE` | No | Sign in, register and password reset attempts per minute from one address. Defaults to 10. |
| `RATE_LIMIT_INVITES_PER_HOUR` | No | Sharing invites per hour from one user. Defaults to 20. |
| `RATE_LIMIT_TOKEN_FAILURES_PER_HOUR` | No | Refused API tokens per hour from one address before its tokens aren't looked at. Only refusals count. Defaults to 30. |

## Monitoring

See [Monitoring](monitoring.md).

| Setting | Required | Description |
|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | No | Where to send logs, traces and metrics, e.g. `http://otel-lgtm:4317`. |
| `PYROSCOPE_SERVER_ADDRESS` | No | Where to send profiles, once profiling is turned on. |
| `OTEL_TRACES_SAMPLER` | No | Keep only some traces, e.g. `parentbased_traceidratio`. Every trace when not set. |
| `OTEL_TRACES_SAMPLER_ARG` | No | The share kept, e.g. `0.25` for a quarter. |

## AI

Only with a `FINTRACK_VERSION` ending in `-ai`. See [AI](ai.md) for setting it up. Uncomment the ones you use in the
compose file to pass them in.

| Setting | Required | Description |
|---|---|---|
| `AI_ENABLED` | No | `true` turns AI on, `false` when not set. The next two do nothing without it. |
| `MCP_ENABLED` | No | `true` lets people connect their own AI clients, `false` when not set. Needs no Ollama. |
| `CHAT_ENABLED` | No | `true` lets people ask about their money in FinTrack, `false` when not set. Needs `OLLAMA_ENDPOINT`. |
| `OLLAMA_ENDPOINT` | With chat | The Ollama server chats run on, e.g. `http://ollama:11434`. |
| `OLLAMA_CONTEXT_LENGTH` | No | How many tokens a model reads at once, `16384` when not set. Too small and it can't see FinTrack's tools. Larger needs more memory. |
