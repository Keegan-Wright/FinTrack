# Monitoring

FinTrack sends logs, traces and metrics over OpenTelemetry, so you can use any tool that accepts OTLP. Nothing is sent
until you set `OTEL_EXPORTER_OTLP_ENDPOINT`, e.g. `http://otel-lgtm:4317`.

[grafana/otel-lgtm](https://github.com/grafana/docker-otel-lgtm) is an easy place to start, with everything in one
container.

## What's captured

No amounts, descriptions or names are sent, only counts, timings and ids. Logs and traces are tagged with the user's id.

### Logs

Structured, and linked to their traces.

### Traces

- Requests, outgoing calls such as TrueLayer, webhooks and push services, and database queries.
- Background jobs and the live update hub.
- Questions to AI models, with how long they took and how many tokens, in the [AI](ai.md) image.
- Bank syncs, broken down by connection, account and card, with what each one changed.

Every trace is kept. To keep a share of them, e.g. on a small server, set OpenTelemetry's own sampler settings:

```yaml
OTEL_TRACES_SAMPLER: parentbased_traceidratio
OTEL_TRACES_SAMPLER_ARG: "0.25"
```

That keeps a quarter of traces.

### Metrics

FinTrack's own, on the `FinanceTracker` meter.

| Metric | Description |
|---|---|
| `fintrack.sync.connection.duration` | How long each connection takes to sync. |
| `fintrack.sync.transactions` | Transactions added or updated by syncs. |
| `fintrack.sync.fetches.failed` | Failed fetches from a bank. |
| `fintrack.sync.oldest_age` | Time since the stalest connection last synced. |
| `fintrack.connections` | Connections by state, such as ok, renewal due or failing. |
| `fintrack.truelayer.throttle.wait` | Time spent waiting on FinTrack's TrueLayer rate limit. |
| `fintrack.notifications.raised` | Notifications raised. |
| `fintrack.notifications.delivered` | Notifications sent by email, webhook or push, and whether they arrived. |
| `fintrack.push.devices_removed` | Push devices removed because their browser stopped taking pushes. |
| `fintrack.row_integrity.failed` | Rows refused on load because they were changed outside FinTrack, by table. See [Row integrity](encryption-keys.md#row-integrity). |
| `fintrack.emails.sent` | Emails sent, and whether the mail server accepted them. |
| `fintrack.sso.failures` | Failed single sign-on attempts, and why. |
| `fintrack.authenticator.codes_reused` | Authenticator codes refused for having been used already. |
| `fintrack.tokens.authentications` | Requests with an API token, and whether they signed in or why they were refused. |
| `fintrack.rules.transactions_changed` | Transactions changed by rules. |
| `fintrack.transfers.decisions` | Transfers found, sent for review or cleared. |
| `fintrack.bills.changes` | Bills added, ended or changing price. |
| `fintrack.bills.transactions_matched` | Transactions matched to or from bills. |
| `fintrack.subscriptions.suggested` | Subscriptions suggested. |
| `fintrack.balances.snapshots_refreshed` | Daily balance snapshots, used for net worth. |

Plus the standard ones from ASP.NET Core, HttpClient, the .NET runtime, Npgsql, Entity Framework Core, Identity, Polly
and Quartz.

## Profiles

The image includes Pyroscope's .NET profiler for CPU, memory, lock and exception profiles. To turn it on, uncomment
the `CORECLR_*`, `LD_PRELOAD` and `PYROSCOPE_*` lines in the compose file and set `PYROSCOPE_SERVER_ADDRESS`, e.g.
`http://otel-lgtm:4040`.

## Grafana dashboards

There are six dashboards in [Grafana/dashboards](../../Grafana/dashboards).

- **Overview.** Health, response times, syncing and backups at a glance.
- **Bank sync.** Connections, syncs, TrueLayer and the scheduled jobs.
- **Notifications and email.** What was sent, and whether it arrived.
- **Sign-ins and pages.** Sign ins, two-factor codes, passkeys, API tokens, permissions and page use.
- **Runtime and database.** The process, .NET runtime, database, rows failing their integrity check, and outgoing
  calls.
- **Logs and traces.** Search logs and find failed or slow requests.

Import them in Grafana, or mount them with [Grafana/dashboards.yaml](../../Grafana/dashboards.yaml) to load them into
otel-lgtm automatically.

## Alerts

[Grafana/alerting](../../Grafana/alerting) has FinTrack's alert rules.

- **Rows failing their integrity check.** Any row refused on load in the last 10 minutes, meaning the database was
  changed outside FinTrack. See [When a row fails its check](encryption-keys.md#when-a-row-fails-its-check).
- **Newest backup too old.** The newest scheduled backup is over 26 hours old, set for daily backups. Raise it in
  `fintrack-backups.yaml` if yours run less often.
- **Backups need attention.** A backup failed after its retries, or the weekly check couldn't restore from the newest.
  FinTrack tells admins too, this still says something when FinTrack can't, e.g. with its mail server down.

The backup alerts stay quiet while backups are off.

To load them, mount the folder at Grafana's `provisioning/alerting`, for otel-lgtm
`/otel-lgtm/grafana/conf/provisioning/alerting`. The rules read from the Prometheus datasource with uid `prometheus`,
otel-lgtm's. Change `datasourceUid` in the file if yours differs. Alerts go to Grafana's default contact point, so set
that up, or a notification policy for `severity=critical` and `severity=warning`, to be told. Grafana only reads
alert rules when it starts, so restart it after they change.
