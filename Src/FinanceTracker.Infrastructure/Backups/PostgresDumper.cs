using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CliWrap;
using CliWrap.Buffered;
using Npgsql;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IPostgresDumper"/> running <c>pg_dump</c> from the PATH. The image puts Postgres 18's client there, see
/// Src/Dockerfile. It's started through CliWrap with its arguments as a list, never through a shell, and given the
/// password in <c>PGPASSWORD</c> rather than on its command line, where other processes could see it.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it's only used when backups are turned on.
/// </remarks>
public sealed partial class PostgresDumper : IPostgresDumper
{
    private const string Program = "pg_dump";

    private readonly string _program;
    private readonly IReadOnlyList<string> _leadingArguments;

    /// <summary>
    /// Runs pg_dump from the PATH.
    /// </summary>
    public PostgresDumper() : this(Program, [])
    {
    }

    /// <summary>
    /// Runs pg_dump another way, e.g. in a container for the tests, where the machine has none.
    /// </summary>
    /// <param name="program">What to start.</param>
    /// <param name="leadingArguments">Its arguments before pg_dump's own, e.g. <c>docker run</c>'s. It's given
    /// <c>PGPASSWORD</c> and <c>PGSSLMODE</c> in its environment to pass on.</param>
    public PostgresDumper(string program, IReadOnlyList<string> leadingArguments)
    {
        _program = program;
        _leadingArguments = leadingArguments;
    }

    /// <inheritdoc/>
    public async Task<PostgresClientVersion> GetVersionAsync(CancellationToken cancellationToken)
    {
        Command command = NewCommand()
            .WithArguments(arguments => arguments.Add(_leadingArguments).Add("--version"));

        BufferedCommandResult result = await RunAsync(() => command.ExecuteBufferedAsync(cancellationToken));

        // e.g. pg_dump (PostgreSQL) 18.7 (Ubuntu 18.7-1.pgdg26.04+5)
        Match version = VersionNumber().Match(result.StandardOutput);
        if (!result.IsSuccess || !version.Success)
        {
            throw new BackupFailedException(
                $"{Program}'s version couldn't be read from \"{result.StandardOutput.Trim()}\".");
        }

        return new PostgresClientVersion(int.Parse(version.Groups["major"].Value, CultureInfo.InvariantCulture),
            version.Value);
    }

    /// <inheritdoc/>
    public async Task DumpAsync(string connectionString, string snapshot, Stream destination,
        CancellationToken cancellationToken)
    {
        NpgsqlConnectionStringBuilder connection = new(connectionString);
        StringBuilder errors = new();

        Command command = NewCommand()
            .WithArguments(arguments => arguments
                .Add(_leadingArguments)
                .Add("--format=custom")
                .Add("--no-password")
                .Add($"--snapshot={snapshot}")
                .Add($"--host={connection.Host}")
                .Add(string.Create(CultureInfo.InvariantCulture, $"--port={connection.Port}"))
                .Add($"--username={connection.Username}")
                .Add($"--dbname={connection.Database}"))
            .WithEnvironmentVariables(environment => environment
                .Set("PGPASSWORD", connection.Password ?? string.Empty)
                .Set("PGSSLMODE", SslMode(connection.SslMode)))
            .WithStandardOutputPipe(PipeTarget.ToStream(destination))
            .WithStandardErrorPipe(PipeTarget.ToStringBuilder(errors));

        // Cancelling kills pg_dump, so a stopped backup doesn't leave it running
        CommandResult result = await RunAsync(() => command.ExecuteAsync(cancellationToken));
        if (!result.IsSuccess)
        {
            throw new BackupFailedException(
                $"{Program} stopped with exit code {result.ExitCode}: {errors.ToString().Trim()}");
        }
    }

    /// <summary>
    /// pg_dump, or how it's run instead, judged by the caller rather than CliWrap, so a failure says what pg_dump
    /// said.
    /// </summary>
    private Command NewCommand() => Cli.Wrap(_program).WithValidation(CommandResultValidation.None);

    /// <summary>
    /// Runs the command, or says pg_dump isn't installed.
    /// </summary>
    /// <param name="run">Runs it.</param>
    /// <exception cref="BackupFailedException">pg_dump isn't on the PATH.</exception>
    private static async Task<T> RunAsync<T>(Func<CommandTask<T>> run)
    {
        try
        {
            return await run();
        }
        catch (Win32Exception ex)
        {
            throw new BackupFailedException(
                $"{Program} isn't installed. The FinTrack image has it; running elsewhere, install PostgreSQL 18's " +
                "client tools and put them on the PATH.", ex);
        }
    }

    /// <summary>
    /// The connection string's SSL mode as libpq names it.
    /// </summary>
    /// <param name="sslMode">Npgsql's SSL mode.</param>
    private static string SslMode(SslMode sslMode) => sslMode switch
    {
        Npgsql.SslMode.Disable => "disable",
        Npgsql.SslMode.Allow => "allow",
        Npgsql.SslMode.Require => "require",
        Npgsql.SslMode.VerifyCA => "verify-ca",
        Npgsql.SslMode.VerifyFull => "verify-full",
        _ => "prefer"
    };

    /// <summary>
    /// A version number, e.g. <c>18.7</c>.
    /// </summary>
    [GeneratedRegex(@"(?<major>\d+)\.\d+")]
    private static partial Regex VersionNumber();
}
