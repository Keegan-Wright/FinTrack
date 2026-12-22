using FinanceTracker.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace FinanceTracker.AppHost.ServiceDefaults;

/// <summary>
/// What every FinTrack service shares. Service discovery, resilient HTTP clients, health checks and OpenTelemetry.
/// </summary>
public static class Extensions
{
    /// <summary>
    /// Where the health checks answer, every check.
    /// </summary>
    internal const string HealthEndpointPath = "/health";

    /// <summary>
    /// The activity source and meter Quartz 4 publishes through, <c>Quartz.Diagnostics.QuartzInstrumentation</c>'s
    /// ActivitySourceName and MeterName.
    /// </summary>
    private const string QuartzInstrumentationName = "Quartz";

    /// <summary>
    /// Where the liveness check answers, only the checks tagged <c>live</c>.
    /// </summary>
    internal const string AlivenessEndpointPath = "/alive";

    /// <summary>
    /// The meter EF Core publishes through.
    /// </summary>
    private const string EntityFrameworkCoreMeterName = "Microsoft.EntityFrameworkCore";

    /// <summary>
    /// The meter the .NET runtime publishes through since .NET 9. CPU, memory, garbage collection, the thread pool,
    /// lock contention and exceptions, the <c>dotnet.*</c> metrics.
    /// </summary>
    private const string RuntimeMeterName = "System.Runtime";

    /// <summary>
    /// The meter Polly, under the HTTP clients' resilience handlers, publishes through. Retries, such as TrueLayer's
    /// 429s, and how long each attempt took, by pipeline.
    /// </summary>
    private const string PollyMeterName = "Polly";

    /// <summary>
    /// OpenTelemetry's resource attribute for the version of the service, see <see cref="ServiceVersion"/>.
    /// </summary>
    private const string ServiceVersionAttribute = "service.version";

    extension<TBuilder>(TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        /// <summary>
        /// Adds OpenTelemetry, the health checks, service discovery, and resilience and service discovery on every HTTP
        /// client.
        /// </summary>
        public void AddServiceDefaults()
        {
            builder.ConfigureOpenTelemetry();

            builder.AddDefaultHealthChecks();

            builder.Services.AddServiceDiscovery();

            builder.Services.ConfigureHttpClientDefaults(http =>
            {
                // Turn on resilience by default
                http.AddStandardResilienceHandler(o => { o.Retry.UseJitter = true; });

                // Turn on service discovery by default
                http.AddServiceDiscovery();
            });
        }

        /// <summary>
        /// Sends logs, traces and metrics through OpenTelemetry, from FinTrack and the libraries it uses.
        /// </summary>
        private void ConfigureOpenTelemetry()
        {
            builder.Logging.AddOpenTelemetry(logging =>
            {
                logging.IncludeFormattedMessage = true;
                logging.IncludeScopes = true;
            });


            // The service's name and instance come from OTEL_SERVICE_NAME and OTEL_RESOURCE_ATTRIBUTES, which Aspire
            // sets so the dashboard files the telemetry under the app's resource. Naming it here would override them.
            // Its version is the build's own, so dashboards can mark each release
            builder.Services.AddOpenTelemetry()
                .ConfigureResource(x =>
                    x.AddAttributes([new KeyValuePair<string, object>(ServiceVersionAttribute, ServiceVersion.Current)])
                        .AddProcessDetector()
                        .AddProcessRuntimeDetector()
                        .AddOperatingSystemDetector()
                        .AddHostDetector()
                        .AddContainerDetector())
                .WithMetrics(metrics =>
                {
                    // Measurements taken inside a sampled trace carry its id, so a point on a latency chart links to a
                    // request that made it
                    metrics.SetExemplarFilter(ExemplarFilterType.TraceBased);

                    // ASP.NET Core's own meters, including Identity's sign ins, authentication and SignalR
                    metrics.AddAspNetCoreInstrumentation()
                        .AddHttpClientInstrumentation();

                    metrics.AddMeter(RuntimeMeterName);

                    metrics.AddNpgsqlInstrumentation();

                    // EF Core's own active contexts, queries and SaveChanges calls, compiled query cache hits and
                    // misses, optimistic concurrency failures and execution strategy retries
                    metrics.AddMeter(EntityFrameworkCoreMeterName);

                    // FinTrack's own, see FinTrackMetrics
                    metrics.AddMeter(FinTrackMetrics.MeterName);

                    // Retries of outgoing calls
                    metrics.AddMeter(PollyMeterName);

                    // Job run times, retries, misfires and the store's operations
                    metrics.AddMeter(QuartzInstrumentationName);
                })
                .WithTracing(tracing =>
                {
                    // A span for each job run and each store write, the jobs' own spans inside them
                    tracing.AddSource(QuartzInstrumentationName);

                    // FinTrack's own spans, the web app's and the services'
                    tracing.AddSource([.. FinTrackActivitySources.All]);

                    tracing
                        .AddAspNetCoreInstrumentation(options =>
                        {
                            options.Filter = TraceFilters.IsTraced;

                            // An exception the request threw, on its span as well as in the logs
                            options.RecordException = true;
                        })
                        .AddHttpClientInstrumentation(options => options.RecordException = true)
                        .AddNpgsql();
                });

            builder.Services.AddSingleton<FinTrackMetrics>();
            builder.AddOpenTelemetryExporters();
        }

        /// <summary>
        /// Exports over OTLP when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set.
        /// </summary>
        private void AddOpenTelemetryExporters()
        {
            bool useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

            if (useOtlpExporter)
            {
                builder.Services.AddOpenTelemetry().UseOtlpExporter();
            }
        }

        /// <summary>
        /// Adds a <c>self</c> check tagged <c>live</c>, healthy whenever the app answers.
        /// </summary>
        private void AddDefaultHealthChecks()
        {
            builder.Services.AddHealthChecks()
                .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Maps the health and liveness checks, only while developing.
        /// </summary>
        public WebApplication MapDefaultEndpoints()
        {
            if (!app.Environment.IsDevelopment())
            {
                return app;
            }

            app.MapHealthChecks(HealthEndpointPath);

            app.MapHealthChecks(AlivenessEndpointPath,
                new HealthCheckOptions { Predicate = r => r.Tags.Contains("live") });

            return app;
        }
    }
}
