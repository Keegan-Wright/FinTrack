using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Tests.Integration.OpenBanking;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// A built Docker image of the app, run beside the one the tests start and sharing its database, keys and stand ins,
/// so the benchmark can time its pages as published, e.g. with the browser app compiled ahead of time. Data
/// Protection's keys are in that database too, so a user signed in on one is signed in on the other.
/// </summary>
public sealed class PerformanceImage : IAsyncDisposable
{
    /// <summary>
    /// How long the image has to start answering.
    /// </summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(2);

    private const string DockerSocket = "/var/run/docker.sock";

    private readonly string _containerName;

    private PerformanceImage(string containerName, Uri address)
    {
        _containerName = containerName;
        Address = address;
    }

    /// <summary>
    /// Where the image answers, plain http on this machine.
    /// </summary>
    public Uri Address { get; }

    /// <summary>
    /// Starts <paramref name="image"/> on this machine's network and waits until it answers.
    /// </summary>
    /// <param name="image">The image, e.g. <c>fintrack:perf-aot</c>.</param>
    /// <param name="app">The tests' app, whose database and settings it shares.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    public static async Task<PerformanceImage> StartAsync(string image, FinTrackAppFixture app,
        CancellationToken cancellationToken)
    {
        int port = FreePort();
        string containerName = $"fintrack-perf-{Guid.NewGuid():N}"[..24];

        List<string> arguments =
        [
            "run", "-d", "--rm", "--name", containerName, "--network", "host",
            "-e", $"HTTP_PORTS={port.ToString(CultureInfo.InvariantCulture)}",
            "-e", $"{FinTrackEnvironment.EncryptionKeys}=" +
                  TestEncryptionKeys.Serialise(FinTrackAppFixture.EncryptionConfiguration),
            "-e", $"{FinTrackEnvironment.EncryptionCurrentKeyId}=" +
                  FinTrackAppFixture.EncryptionConfiguration.CurrentKeyId,
            "-e", $"{FinTrackEnvironment.TrueLayerBaseAuthUrl}={app.TrueLayer.AuthUrl}",
            "-e", $"{FinTrackEnvironment.TrueLayerBaseDataUrl}={app.TrueLayer.DataUrl}",
            "-e", $"{FinTrackEnvironment.TrueLayerAuthRedirectUrl}={app.TrueLayer.AuthUrl}redirect",
            "-e", $"{FinTrackEnvironment.TrueLayerClientId}={FakeTrueLayer.ClientId}",
            "-e", $"{FinTrackEnvironment.TrueLayerClientSecret}={FakeTrueLayer.ClientSecret}",
            "-e", $"{FinTrackEnvironment.PublicIpAddress}=127.0.0.1",
            "-e", $"{FinTrackEnvironment.Culture}=en-GB",
            "-e", $"TZ={TimeZoneInfo.Local.Id}",
            "-e", $"ConnectionStrings__{FinTrackResources.Database}={app.DatabaseConnectionString}",
            image
        ];

        await DockerAsync(arguments, cancellationToken);

        PerformanceImage started = new(containerName, new Uri($"http://localhost:{port}/"));

        try
        {
            await started.WaitUntilAnsweringAsync(cancellationToken);
        }
        catch
        {
            await started.DisposeAsync();
            throw;
        }

        return started;
    }

    /// <summary>
    /// The CPU time the container has used since it started and the memory it uses now, as <c>docker stats</c> counts
    /// it. Read from Docker's API, as the image has no shell to read them in.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<ServerUsage> UsageAsync(CancellationToken cancellationToken)
    {
        using HttpClient docker = new(new SocketsHttpHandler
        {
            ConnectCallback = static async (_, token) =>
            {
                Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                await socket.ConnectAsync(new UnixDomainSocketEndPoint(DockerSocket), token);
                return new NetworkStream(socket, ownsSocket: true);
            }
        });

        using JsonDocument stats = JsonDocument.Parse(await docker.GetStringAsync(
            $"http://docker/containers/{_containerName}/stats?stream=false&one-shot=true", cancellationToken));

        JsonElement root = stats.RootElement;

        long cpuNanoseconds = root.GetProperty("cpu_stats").GetProperty("cpu_usage").GetProperty("total_usage")
            .GetInt64();

        JsonElement memory = root.GetProperty("memory_stats");

        long inactiveFile = memory.TryGetProperty("stats", out JsonElement detail) &&
                            detail.TryGetProperty("inactive_file", out JsonElement inactive)
            ? inactive.GetInt64()
            : 0;

        return new ServerUsage(TimeSpan.FromMicroseconds(cpuNanoseconds / 1000.0),
            memory.GetProperty("usage").GetInt64() - inactiveFile);
    }

    /// <summary>
    /// Stops and removes the container.
    /// </summary>
    public async ValueTask DisposeAsync() =>
        await DockerAsync(["rm", "-f", _containerName], CancellationToken.None);

    private async Task WaitUntilAnsweringAsync(CancellationToken cancellationToken)
    {
        using HttpClient http = new() { BaseAddress = Address, Timeout = TimeSpan.FromSeconds(5) };
        Stopwatch waited = Stopwatch.StartNew();

        while (waited.Elapsed < StartTimeout)
        {
            try
            {
                using HttpResponseMessage response = await http.GetAsync("Account/Login", cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // Not listening yet
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        throw new TimeoutException($"The image didn't answer on {Address} within {StartTimeout}.");
    }

    private static async Task DockerAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        ProcessStartInfo start = new("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process docker = Process.Start(start)!;
        Task<string> error = docker.StandardError.ReadToEndAsync(cancellationToken);
        await docker.StandardOutput.ReadToEndAsync(cancellationToken);
        await docker.WaitForExitAsync(cancellationToken);

        if (docker.ExitCode != 0)
        {
            throw new InvalidOperationException($"docker {arguments[0]} failed: {await error}");
        }
    }

    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
