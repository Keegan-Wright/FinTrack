# Testing

Tests use [TUnit](https://tunit.dev), with bUnit for components and Playwright for the browser.

## Unit tests

```sh
dotnet test --project Test/FinanceTracker.Tests.Unit.Domain
```

There's one project per area: `Domain`, `Infrastructure`, `FinanceTracker` (the web host) and `Client`. They need
nothing running, the database tests use SQLite in memory.

## Integration tests

```sh
dotnet test --project Test/FinanceTracker.Tests.Integration
```

These start the whole app through Aspire, so they need Docker and a trusted development certificate. TrueLayer, email
and single sign-on are faked. The UI tests drive the app in Chromium, which Playwright installs on first run.

Run part of them with a filter, for example only the UI tests:

```sh
dotnet test --project Test/FinanceTracker.Tests.Integration -- --treenode-filter '/*/FinanceTracker.Tests.Integration.Ui/*/*'
```

A failed UI test saves a Playwright trace, which you can open at [trace.playwright.dev](https://trace.playwright.dev).

## Modules

The core's suites run on the plain build, with no module built in. Each module is tested on its own, in its own CI job
built with the module in. That job runs:

- the core's tests where the module meets it, tagged `[Category("AiModule")]`. Files only about the module, such as
  those in an `Ai` folder, are left out of the plain build by the project file, the rest sit behind `#if FINTRACK_AI`
- the module's own tests, in `Test/Modules/<Name>/`
- its image, as it ships

To run a module's tests locally, build with it in and filter by its category:

```sh
export FinTrackAi=true
dotnet build Test/FinanceTracker.Tests.Integration
dotnet test --project Test/FinanceTracker.Tests.Integration --no-build -- --treenode-filter "/*/*/*/*[Category=AiModule]"
```

`AiModuleBuildTests` checks the plain build has none of the module and the AI build has all of it.

## Before you push

```sh
Scripts/check.sh                  # both builds and their unit tests
Scripts/check.sh --integration    # the integration and browser tests too, needs Docker
Scripts/check.sh --only plain     # one build, plain or ai
```

This runs what CI runs on a pull request. Both builds in Release, the core's unit tests on the plain build, and the
AI module's tests on the AI build. Code behind `#if FINTRACK_AI` or its `#else` only compiles in one of the two
builds, so a change can pass one and fail the other.

It sets `FinTrackAi` on every command, so a `FinTrack.local.props` that turns the AI module on doesn't hide the
plain build. Each step's output goes to `TestResults/check`, and a failed step shows the end of its log. The published
image tests are left to CI.

## Coverage

```sh
Scripts/coverage.sh              # unit and integration tests
Scripts/coverage.sh --unit-only  # quicker, no Docker needed
```

This runs the tests with [dotnet-coverage](https://learn.microsoft.com/dotnet/core/additional-tools/dotnet-coverage)
and writes an HTML report to `TestResults/Coverage/report`. The integration tests count the app's code as well, as the
app Aspire starts picks up the coverage profiler from the test run. `Test/CodeCoverage.xml` keeps it to FinTrack's own
code, leaving out the tests, the AppHost, migrations and generated code. Code in the browser isn't measured, only the
Client's unit tests and its server-side rendering count.

Every pull request gets the same numbers as a comment, updated on each push, and in the build's summary. They're for
information, a drop doesn't fail the build.

## Writing tests

- Arrange, act and assert, each marked with a comment.
- Set up data with the scenario builder in `FinanceTracker.Tests.Unit.Shared`, e.g.
  `await Scenario.Do(s => s.UserScenario.WithUser(Username))`.
- Use made up names and numbers, never real ones.
- UI tests act like a user, clicking and typing rather than calling code.

## Screenshots

The README's screenshots come from a test with six months of made up data. It only runs when asked for:

```sh
dotnet test --project Test/FinanceTracker.Tests.Integration -- --treenode-filter '/*/*/ScreenshotTests/*'
```

The images are saved to `Docs/images`. Run it again when a page they show changes.

## Performance

A test times what the heaviest pages ask the server for, and each page in Chromium with its CPU slowed to about a mid
range phone's, for a made up user with three years of history. It only runs when asked for, to compare a change with
before it:

```sh
dotnet test --project Test/FinanceTracker.Tests.Integration -c Release -- \
  --treenode-filter '/*/*/PerformanceTests/Pages_AreTimed'
```

| Variable | Does |
|---|---|
| `FINTRACK_PERF_TRANSACTIONS` | How many transactions the user has, `10000` when not set. |
| `FINTRACK_PERF_RUNS` | How many times each call and page is timed after a warm up, `5` when not set. Use more, e.g. `15`, to tell a small change from noise. |
| `FINTRACK_PERF_CPU_SLOWDOWN` | How many times slower the browser's CPU runs, `4` when not set. |
| `FINTRACK_PERF_PROFILE` | `true` to profile each page's CPU too. The report sums where the time went by script, and a `.cpuprofile` per page opens in the browser's developer tools. |
| `FINTRACK_PERF_IMAGE` | A built image to time the pages on, e.g. `fintrack:perf`, rather than the app the tests build. |

The report goes to `TestResults/performance-<date>.md`. Each page is timed to when it's shown, when the app runs in the
browser and when nothing on it is still loading.

Time pages on an image. The app the tests build isn't trimmed or compiled ahead of time, so its pages are a lot slower
than the published ones. Build one with `docker build -f Src/Dockerfile -t fintrack:perf .`, then set
`FINTRACK_PERF_IMAGE=fintrack:perf`. The image runs beside the tests' app, sharing its database, so the made up user is
signed in on both. The server calls are always timed on the tests' app.

Don't build or use the machine for much else while it runs, or the times will be off.

### A whole session

A second test clicks through a normal session for a user with a long, busy history: opening the app, the transactions
over the last 30 days and any time, scrolling to the end, a search, tagging a transaction, then reports, budgets,
accounts, net worth and back to the dashboard. Each step is timed in the browser, with what the app ran in Postgres for it. On an
image it also gets the app's CPU time and memory from Docker.

```sh
FINTRACK_PERF_IMAGE=fintrack:perf dotnet test --project Test/FinanceTracker.Tests.Integration -c Release -- \
  --treenode-filter '/*/*/SessionTests/Session_IsMeasured'
```

| Variable | Does |
|---|---|
| `FINTRACK_PERF_SESSION_TRANSACTIONS` | How many transactions the user has, `100000` when not set. |
| `FINTRACK_PERF_SESSION_YEARS` | How many years their history goes back, `10` when not set. |
| `FINTRACK_PERF_SESSION_ACCOUNTS` | How many accounts they have, `8` when not set. |
| `FINTRACK_PERF_SESSION_RUNS` | How many times the session is timed after a warm up, `3` when not set. |

`FINTRACK_PERF_CPU_SLOWDOWN` and `FINTRACK_PERF_IMAGE` work as above. The report goes to
`TestResults/session-<date>.md`, with a `.cpuprofile` for each step from one more run. For a quick check that every
step still works, use a small history, e.g.
`FINTRACK_PERF_SESSION_TRANSACTIONS=2000 FINTRACK_PERF_SESSION_YEARS=1 FINTRACK_PERF_SESSION_RUNS=1`.

### Benchmarks

`Test/FinanceTracker.Benchmarks` measures the server's side more closely with [BenchmarkDotNet](https://benchmarkdotnet.org):
time and memory per call for the heaviest service calls (accounts, budgets, reports, transactions), decrypting a value,
the API's JSON and the dashboard's chart points. It needs Docker. It starts a throwaway Postgres and seeds it once with
the same made up user as the test above, sized by `FINTRACK_PERF_TRANSACTIONS`.

```sh
dotnet run -c Release --project Test/FinanceTracker.Benchmarks -- --filter '*'
```

Anything after `--` goes to BenchmarkDotNet, e.g. `--filter '*Budget*'` for one class or `--job short` for a quicker,
rougher run. A full run takes a while. BenchmarkDotNet's Markdown, HTML and CSV reports go to
`TestResults/benchmarks-<date>/results`.

The benchmarks run on the server's .NET, not in the browser. The chart points and JSON reading compare one version of
the code with another, not how long they take on a phone.

## Evaluating AI models

A test asks models questions with known answers, over made up data on a fixed day, to compare models or see what a
change to the tools or the prompt does. It only runs when asked for, needs the AI build, and a real Ollama with the
models pulled:

```sh
FINTRACK_EVAL_OLLAMA=http://localhost:11434 FINTRACK_EVAL_MODELS=qwen3.5:9b,qwen3.5:4b \
  dotnet test --project Test/FinanceTracker.Tests.Integration -- \
  --treenode-filter '/*/*/AiEvaluationTests/Models_AreEvaluated'
```

| Variable | Does |
|---|---|
| `FINTRACK_EVAL_OLLAMA` | The Ollama to ask. |
| `FINTRACK_EVAL_MODELS` | The models, separated by commas, `qwen3.5:9b,qwen3.5:4b` when not set. |
| `FINTRACK_EVAL_REPEATS` | How many times to ask each question, `3` when not set. Answers vary from one run to the next. |
| `FINTRACK_EVAL_THINK` | `false` to have models that can think not do so before they answer, on when not set as chats start with it on. Models that always think do so either way. |

The report goes to `TestResults/ai-evaluation-<date>.md`, after every answer, so stopping early keeps what's done. It quotes
every wrong answer, and right ones with amounts that aren't in the data the model looked up.

> [!NOTE]
> This builds the app, even with `--no-build`, as the test host builds what it starts. Restart the app afterwards if it
> was running.

Don't build or use the AI chat while it runs, or the times will be off.

Each question is asked in a new chat, and its follow ups in the same one, as they lean on what came before.

Answers are scored on their amounts and words rather than by another model. An amount that isn't in the data looked up,
the question, the known answer or what was said before makes it wrong. `EvaluationUserTests` checks the known answers
against the tools in every run of the AI module's tests.

The report gives three sets apart:

| Set | Questions |
|---|---|
| First | The first 17, kept as they were to compare with earlier runs. |
| Later | Banks, accounts, days, rules and follow ups. |
| Held out | Never change a tool or the prompt for these. They show whether a change helps in general. |
