# Running locally

FinTrack runs locally through the .NET Aspire AppHost, which starts Postgres, a mail catcher and the app together.

## You'll need

- The .NET 11 SDK.
- Docker, for Postgres and the mail catcher.
- A trusted development certificate, `dotnet dev-certs https --trust`.
- TrueLayer sandbox credentials, see [Your bank connection](../self-hosting/open-banking.md).

## Secrets

Settings go in the AppHost's user secrets. The setup script asks for each one, the required ones first, then the
optional ones, which you can skip. It's safe to run again, a blank answer keeps what's set.

```sh
Scripts/setup-aspire.sh
```

Anything required that's still missing when the app starts is asked for by the Aspire dashboard, and FinTrack waits
until it's given. Tick "Save to user secrets" there to keep it. The rest of this section sets them by hand.

```sh
cd Src/FinanceTracker.AppHost
dotnet user-secrets set "Encryption:Keys" "1:$(openssl rand -base64 32)"
dotnet user-secrets set "Encryption:CurrentKeyId" "1"
dotnet user-secrets set "OpenBanking:TrueLayer:PublicIpAddress" "<your public IP>"
dotnet user-secrets set "OpenBanking:TrueLayer:AuthRedirectUrl" "https://localhost:7180/ProviderSetup"
```

Add the redirect URL to your TrueLayer app's allowed redirect URIs too. TrueLayer then sends you back to FinTrack once
you've approved access. `https://console.truelayer.com/redirect-page` shows the code to paste instead.

Then point TrueLayer at the sandbox. The script asks for your client id and secret.

```sh
Scripts/truelayer-env.sh --sandbox
```

`--live` switches back to real banks.

Enable Banking is optional, beside TrueLayer. The setup script can make its private key and certificate, into
`~/.local/share/FinTrack/enable-banking`, for you to register with an application in Enable Banking's Control Panel.
By hand, set `OpenBanking:EnableBanking:ApplicationId`, `OpenBanking:EnableBanking:PrivateKeyPath` and
`OpenBanking:EnableBanking:AuthRedirectUrl`, `https://localhost:7180/ProviderSetup` locally, and optionally
`OpenBanking:EnableBanking:Countries`. The application's sandbox banks work for every country.

Plaid is optional too. The setup script fills in its sandbox, `https://sandbox.plaid.com`, `US,CA` and the redirect
URL and asks for your client id and sandbox secret from Plaid's dashboard. By hand, set `OpenBanking:Plaid:BaseUrl`,
`OpenBanking:Plaid:ClientId`, `OpenBanking:Plaid:Secret`, `OpenBanking:Plaid:AuthRedirectUrl` and
`OpenBanking:Plaid:Countries`. Sign in to a sandbox bank with `user_good` and `pass_good`.

Single sign-on is optional. Set `OIDC:Authority`, `OIDC:ClientId` and `OIDC:ClientSecret` to use it, with
`https://localhost:7180/signin-oidc` as the redirect URI.

Scheduled backups are optional too. Set the folder they're written to and a key ring for them.

```sh
dotnet user-secrets set "Backups:Path" "$HOME/.local/share/FinTrack/backups"
dotnet user-secrets set "Backups:EncryptionKeys" "1:$(openssl rand -base64 32)"
dotnet user-secrets set "Backups:CurrentKeyId" "1"
```

FinTrack runs on your machine here, not in the image, so making a backup needs PostgreSQL 18's `pg_dump` and
`pg_restore` on your PATH. Without them the backup fails and says so.

## Running

From the repo root, with the [Aspire CLI](https://aspire.dev):

```sh
aspire run
```

Postgres is on port 5432 each run, so a database tool keeps its connection. Set `Postgres:Port` in the AppHost's
settings to use another, or leave it empty for a free port. The integration tests use a free port, so they can run
beside the app.

Or `dotnet run --project Src/FinanceTracker.AppHost`, or run the AppHost from your IDE.

To run with the AI module built in, the way the image's `-ai` tags are, add a `FinTrack.local.props` beside
`Directory.Build.props`. It's untracked, and every project reads it however it's built, the IDE, the command line or
Aspire:

```xml
<Project>
  <PropertyGroup>
    <FinTrackAi>true</FinTrackAi>
  </PropertyGroup>
</Project>
```

Delete it to go back to the plain build, or pass `-p:FinTrackAi=false` for one build. For a one-off run without the
file, `FinTrackAi=true aspire run` works too. An IDE's own MSBuild settings may not reach every project, the browser
project in particular, so use the file there.

The AI build has its own output folders, `bin/ai` and `obj/ai` in each project.

### Ollama

The AI build runs Ollama beside FinTrack, keeps its models in a volume, pulls `qwen3.5:9b` and `qwen3.5:4b` on first
start (about 10 GB) and passes its address to FinTrack as `OLLAMA_ENDPOINT`. It runs on your GPU when it finds one:

- NVIDIA on Linux, with the NVIDIA Container Toolkit, or on Windows with Docker Desktop's WSL 2 engine.
- AMD on Linux, through ROCm.
- Otherwise the CPU. Docker can't pass an AMD card through on Windows, or any GPU on a Mac, so there install Ollama
  yourself and point FinTrack at it with `Ollama:Endpoint`.

Change it with these AppHost settings, in user secrets or as environment variables, e.g. `Ollama__Gpu=none`:

| Setting | Does |
|---|---|
| `Ollama:Gpu` | `nvidia`, `amd` or `none`, instead of looking. `none` when a card's found but Docker can't use it. |
| `Ollama:Model` | The models to pull, separated by commas, `qwen3.5:9b,qwen3.5:4b` when not set. |
| `Ollama:Endpoint` | An Ollama you run yourself, e.g. `http://localhost:11434`. No container starts. |
| `Ollama:Port` | `11434` unless set, Ollama's usual port, so other tools on this machine, e.g. a chat app, can reach it. |
| `Ollama:ContextLength` | How many tokens a model reads at once, `16384` unless set. Ollama's own default is too small for the tools, it cuts the start of the prompt. |
| `Ollama:Enabled` | `false` to run without Ollama, with AI clients on and the chat off. The integration tests do this and set their own. |

The Aspire dashboard links to the app, its logs and traces, and Mailpit, where any emails end up.
