# Architecture

FinTrack is a Blazor app. The server renders the sign in pages and hosts the API, and everything else runs in the
browser as WebAssembly, calling that API.

## Projects

| Project | What it holds |
|---|---|
| `FinanceTracker` | The web host. API endpoints, the sign in pages, background jobs and the live update hub. |
| `FinanceTracker.Client` | The pages and components that run in the browser, and the HTTP clients for the API. |
| `FinanceTracker.Client.Common` | The shared building blocks pages are made from like headers, sections, stats, money text, the search field, the page and dialog bases with the loading overlay. |
| `FinanceTracker.Contracts` | What the server and browser share. Requests, responses, routes and service interfaces. |
| `FinanceTracker.Domain` | The entities and their rules, with no dependencies on the database or web. |
| `FinanceTracker.Infrastructure` | The services behind the API, the database context, the bank aggregators, exports and notifications. |
| `FinanceTracker.Infrastructure.Common` | What any database context can share, the core's or a module's. Column encryption, blind indexes, row integrity tags and key rotation. |
| `FinanceTracker.Infrastructure.Migrations` | The database migrations. |
| `FinanceTracker.Emails` | Email templates, rendered from Razor components. |
| `FinanceTracker.Design` | The theme and money colours, used by both the app and emails. |
| `FinanceTracker.Telemetry` | Metrics, trace sources and log tags. |
| `FinanceTracker.AppHost` | Runs everything locally, see [Running locally](running-locally.md). |
| `FinanceTracker.AppHost.ServiceDefaults` | Shared setup such as telemetry and health checks, and the app's setting names. |
| `Generators/` | Source generators for registering services. |
| `Modules/Ai/` | The AI module, `FinanceTracker.Ai` on the server, `FinanceTracker.Ai.Client` in the browser and `FinanceTracker.Ai.Contracts` between them. Only built in with `FinTrackAi=true`, see [Modules](#modules). |

## Registering services

Services aren't registered by hand. Mark a class with `[Scoped<T>]`, `[Singleton<T>]` or `[Transient<T>]` and
`[InjectionCategory]`, and a source generator registers it against its interface on the server, in the browser, or
both.

The same interface often has one of each. The server's does the work:

```csharp
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBillsService>]
public class BillsService : ServiceBase<BillsService>, IBillsService
```

And the browser's calls the API:

```csharp
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IBillsService>]
public sealed class BillsApiClient : IBillsService
```

Validators are shared by both:

```csharp
[InjectionCategory(InjectionCategoryType.Validator, ServiceDestinationType.Server | ServiceDestinationType.Client)]
[Scoped<IValidator<SplitTransaction>>]
public class SplitTransactionValidator : AbstractValidator<SplitTransaction>
```

Each app then calls the generated `AddFinanceTrackerServices` and `AddFinanceTrackerValidators` in its `Program.cs`.

## API JSON

The API's JSON code is written as AOT `ApiJsonContext` in `FinanceTracker.Contracts.Api` lists what the API sends and receives, and both ends use it,
the browser's calls through `ApiJson.Options` and the server through its JSON options. The AI module has its own,
`AiJsonContext`.

Add a new request or response type to `ApiJsonContext`. One left out still works, through reflection, only slower, so
`ApiJsonContextTests` checks every type the service interfaces send or return is there.

What pages hand from the prerender to the browser with `[PersistentState]` works the same way, through
`PageStateSerializer` and its own `PageStateJsonContext` in `FinanceTracker.Client/State`. Add a new persisted
property's type there, `PageStateJsonContextTests` checks every one is.

## Modules

A module is a feature only some installs want, built into its own variant of the image rather than switched off in every one. Each
lives in `Src/Modules/<Name>/` with a matching solution folder. AI is the only one, built in with `FinTrackAi=true` for
the image's `-ai` tags. The plain tags have none of its code, packages, pages or tables.

- The build switch adds the module's projects and defines `FINTRACK_AI`. Files only about the module, the client's
  `Ai` folder and the server's `Extensions/AiModuleHostExtensions.cs`, are left out of the plain build by the project
  file. The few shared files that wire it in, such as each `Program.cs`, use `#if FINTRACK_AI`.
- The client's router, layout and slots only know `IClientModules`, which loads the modules built in. It's
  `AiModuleLoader` in the AI build and `NoClientModules`, which does nothing, in the plain one.
- The module's browser assembly is lazy loaded, after the app has started, except in the images, see
  [WebAssembly AOT](#webassembly-aot). The app can't refer to its types, so a module shows its components in the app's
  slots instead, the app bar, the menu, the menu's Settings group and Your
  profile. A component marked `[ModuleSlot(ModuleSlots.AppBar)]` shows wherever the app has a
  `<ModuleSlot Name="@ModuleSlots.AppBar"/>`. The module loads too late to register services, so the app registers
  what its components inject, in `FinanceTracker.Client/Ai`.
- Its API is mapped onto the app's, in `ApiEndpoints.cs`, so it shares the app's sign in, token and request rules.
- Its data goes in the user's backup through `IBackupSection`, one file per module, e.g. `ai.json`.
- Each user turns AI on for themselves in Your profile. Until they do, its menu entry and app bar button stay hidden.
  The install turns on AI, AI clients and the chat with `AI_ENABLED`, `MCP_ENABLED` and `CHAT_ENABLED`, all off to start
  with, see `AiSettings`. Only the chat needs an Ollama server, which the AppHost runs locally, see
  [Running locally](running-locally.md#ollama).
- Its tables live in their own schema, `ai`, with their own migrations history, so moving back to the plain image
  leaves them alone. They're encrypted and tagged like the core's, with the same keys, and rotated at startup after the
  core's. Its migrations are made from the module's project on its own:

  ```sh
  dotnet ef migrations add <Name> --project Src/Modules/Ai/FinanceTracker.Ai \
    --startup-project Src/Modules/Ai/FinanceTracker.Ai --output-dir Persistence/Migrations
  ```

### How AI answers

- Tools are methods marked `[AiTool]`, over the services in Contracts, and `IAccountReader` in Infrastructure.Common
  for accounts. The same ones serve the chat and MCP. Each call runs as the signed-in user, and none changes anything.
- `IAiProvider` is a kind of service models run on, Ollama the only one so far. It lists models, says what each can do,
  and makes the `IChatClient` the chat talks through.
- `AiChatService` saves the question, builds the prompt with as much of the chat as fits, and streams the answer as
  server-sent events. Messages are stored the same whichever provider they came from.
- Nothing shown for checking an answer comes from the model. Sources and refused lookups come from its tool calls, and
  `AmountChecker` looks for its amounts in what the tools returned.
- Tools refuse tags, accounts and banks the user doesn't have, with the ones they do, rather than finding nothing.
- Every tool's description goes with every question, so a new one leaves less room for the chat. Prefer widening a tool
  to adding one.
- Answers are parsed as Markdown and drawn from a short list of plain elements. Never HTML, links or images.
- `ReadReceiptsAsync` is a Quartz job that reads receipts for each user with AI on, every 15 minutes until an admin
  changes it. The module adds it with its own `AddQuartz` call, which Quartz merges with the app's. Its starting
  schedule is in `AiScheduledJobs`, declared with `JobSchedules` from Infrastructure.Common as the app's
  `ScheduledJobs` are, so it shows on the Automation page like the app's jobs. It works as
  each user through `IUserScopeFactory`, and reads and saves through `IReceiptTextStore`, both in
  Infrastructure.Common. The text goes in the core's `Documents.Text`, so search finds it without the module.

## Data

- Postgres through Entity Framework Core. Migrations run when the app starts.
- Sensitive columns are encrypted, see [Encryption keys](../self-hosting/encryption-keys.md). The encryption, blind
  indexes and row integrity tags live in `FinanceTracker.Infrastructure.Common`. A context gets them by implementing
  `IEncryptedContext`, calling `UseEncryptedContext()` when it's configured, and `UseEncryption` and
  `UseRowIntegrity` when its model is built.
- Each user only sees their own data, plus what's been shared with them.

## Bank aggregators

FinTrack reaches banks through an open banking service, an aggregator, such as TrueLayer, Enable Banking or Plaid.
Each one implements `IBankAggregator`, which connects banks and fetches accounts, cards, balances, transactions,
standing orders and direct debits in FinTrack's own shapes. Nothing outside it sees the service's API.

An aggregator is only used once its settings are all filled in. `IBankAggregators` lists those that are, and finds the
one a connection syncs through. The bank list merges every configured aggregator's banks, each marked with its
aggregator, and one that can't be reached is left out rather than failing the page.

Connecting is a round trip. `OpenBankingService` keeps the sign in the user started, its random `state`, aggregator and
the connection being renewed or added to, in the cache for an hour. The bank sends the user back to the Bank
connections page with the code and the state, which has to match. A code pasted in by hand has no state, and finishes
the sign in the user started. A code in the address without a state is only filled in, so a link from elsewhere can't
connect a bank by itself.

A connection is a bank. It holds a `BankAuthorisation`, a consent with its tokens, for each aggregator the bank is
authorised through, and syncs through one of them at a time. When that one can't sync, because its consent has lapsed
or it has no token, the sync moves to whichever other one lasts longest. Each account keeps its id with every
aggregator it's been seen through, so a second aggregator finds the same accounts by their sort code and number, and
transactions that come through it again aren't stored twice.

A paused connection, `SyncPaused`, keeps its data but is left out of syncs, renewal notices and the connection health
metrics. The flag is encrypted, so those queries check it once the connections are loaded. Removing one calls each
aggregator's `RevokeAsync` first, then `BankConnectionRemoval` deletes it. The database cascades its accounts and
everything with a foreign key to them, and `BankConnectionRemoval` clears what only holds their ids, such as payday
allocations, savings goals, shares, money owed and settle up.

- TrueLayer's is `TrueLayerAggregator`, over `ITrueLayerApiService`, which calls its API in its own shapes.
- Enable Banking's is `EnableBankingAggregator`, over `IEnableBankingApiService`. Each request carries a JWT that
  FinTrack signs itself with its application's private key. There are no tokens, so the session id stands in for
  them, and accounts are known by the hash Enable Banking keeps the same when the consent is renewed. It gives no
  standing orders or direct debits, and its card accounts aren't synced yet.
- Plaid's is `PlaidAggregator`, over `IPlaidApiService`. It uses Plaid's Hosted Link, which sends the user back with
  no code of its own, so the sign in's state is sent as the code too, and the link token is kept in the cache under
  it until the code comes back to be swapped for an access token. Plaid's access tokens don't expire, so the access
  token is the refresh token too, with a day's lifetime so the item is checked daily. Its bank list is one choice,
  `StandsForAnyBank`, as the user picks their bank on Plaid's page. It gives no standing orders, direct debits or
  account numbers, so its accounts can't be matched with another aggregator's.

## Background jobs

Quartz runs the scheduled work, such as bank syncs, notifications and daily balance snapshots. Jobs are stored in
Postgres, and admins can see and run them from the Automation page. At startup, before Quartz starts, the app deletes stored jobs whose class
this build doesn't have, with their schedules. A module's job is left behind like this when an install moves to an
image without the module.

## WebAssembly AOT

The images compile the browser app ahead of time (`FinTrackWasmAot=true` in the Dockerfile), rather than having .NET
interpret it in the browser. Every page faster. Roughly doubles the initial download.

- It needs the `wasm-tools` workload, which the Dockerfile installs with Python for its compiler. Local builds and the
  Aspire AppHost don't use it, as the workload's build tasks can't run in the AppHost's build. Where the workload is
  installed, the client's project file keeps it out of builds without AOT.
- The server is compiled ahead of time too, with ReadyToRun (`FinTrackReadyToRun=true` in the Dockerfile). It starts
  about a quarter faster with less memory, for a bigger image. It's switched on in `FinanceTracker.csproj` only, as
  the browser app can't have it.
- A lazy loaded assembly isn't compiled ahead of time, and the runtime fails as it starts if one's loaded alongside the
  compiled app. So with AOT the AI module's assembly is part of the app from the start, and `AiModuleLoader` loads it
  by name, under `#if FINTRACK_WASM_AOT`.
