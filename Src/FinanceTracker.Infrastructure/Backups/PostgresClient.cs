using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CliWrap;
using CliWrap.Buffered;
using CliWrap.Builders;
using Npgsql;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IPostgresClient"/> running <c>pg_dump</c> and <c>pg_restore</c> from the PATH. The image puts Postgres
/// 18's client there, see Src/Dockerfile. They're started through CliWrap with their arguments as a list, never through
/// a shell, and pg_dump is given the password in <c>PGPASSWORD</c> rather than on its command line, where other
/// processes could see it.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it's only used when backups are turned on.
/// </remarks>
public sealed partial class PostgresClient : IPostgresClient
{
    private const string Dump = "pg_dump";
    private const string Restore = "pg_restore";

    private readonly string? _wrapper;
    private readonly IReadOnlyList<string> _wrapperArguments;

    /// <summary>
    /// Runs the tools from the PATH.
    /// </summary>
    public PostgresClient()
    {
        _wrapperArguments = [];
    }

    /// <summary>
    /// Runs the tools through another program, e.g. in a container for the tests, where the machine has none.
    /// </summary>
    /// <param name="wrapper">What to start, given the tool's name and arguments after its own.</param>
    /// <param name="wrapperArguments">Its arguments before the tool's name, e.g. <c>docker run</c>'s. It's given
    /// <c>PGPASSWORD</c> and <c>PGSSLMODE</c> in its environment to pass on, and the dump to list on its input.
    /// </param>
    public PostgresClient(string wrapper, IReadOnlyList<string> wrapperArguments)
    {
        _wrapper = wrapper;
        _wrapperArguments = wrapperArguments;
    }

    /// <inheritdoc/>
    public async Task<PostgresClientVersion> GetVersionAsync(CancellationToken cancellationToken)
    {
        Command command = NewCommand(Dump, static arguments => arguments.Add("--version"));

        BufferedCommandResult result = await RunAsync(Dump, () => command.ExecuteBufferedAsync(cancellationToken));

        // e.g. pg_dump (PostgreSQL) 18.7 (Ubuntu 18.7-1.pgdg26.04+5)
        Match version = VersionNumber().Match(result.StandardOutput);

        if (!result.IsSuccess || !version.Success)
        {
            throw new BackupFailedException(
                $"{Dump}'s version couldn't be read from \"{result.StandardOutput.Trim()}\".");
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

        Command command = NewCommand(Dump, arguments => arguments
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
        CommandResult result = await RunAsync(Dump, () => command.ExecuteAsync(cancellationToken));

        if (!result.IsSuccess)
        {
            throw new BackupFailedException(
                $"{Dump} stopped with exit code {result.ExitCode}: {errors.ToString().Trim()}");
        }
    }

    /// <inheritdoc/>
    public async Task<int> ListAsync(Stream dump, CancellationToken cancellationToken)
    {
        // Without a file pg_restore reads the dump from its input
        Command command = NewCommand(Restore, static arguments => arguments.Add("--list"))
            .WithStandardInputPipe(PipeSource.FromStream(dump));

        BufferedCommandResult result =
            await RunAsync(Restore, () => command.ExecuteBufferedAsync(cancellationToken));

        if (!result.IsSuccess)
        {
            throw new BackupFailedException(
                $"{Restore} couldn't read the dump, exit code {result.ExitCode}: {result.StandardError.Trim()}");
        }

        // Each item is a line, the header's lines start with a semicolon
        return result.StandardOutput.Split('\n')
            .Count(static x => x.Length > 0 && !x.StartsWith(';'));
    }

    /// <summary>
    /// A tool, or how it's run instead, judged by the caller rather than CliWrap, so a failure says what the tool said.
    /// </summary>
    /// <param name="tool">pg_dump or pg_restore.</param>
    /// <param name="toolArguments">Adds the tool's own arguments.</param>
    private Command NewCommand(string tool, Action<ArgumentsBuilder> toolArguments)
    {
        if (_wrapper is null)
        {
            return Cli.Wrap(tool)
                .WithArguments(toolArguments)
                .WithValidation(CommandResultValidation.None);
        }

        return Cli.Wrap(_wrapper)
            .WithArguments(arguments =>
            {
                arguments.Add(_wrapperArguments).Add(tool);
                toolArguments(arguments);
            })
            .WithValidation(CommandResultValidation.None);
    }

    /// <summary>
    /// Runs the command, or says the tool isn't installed.
    /// </summary>
    /// <param name="tool">pg_dump or pg_restore, for the message.</param>
    /// <param name="run">Runs it.</param>
    /// <exception cref="BackupFailedException">The tool isn't on the PATH.</exception>
    private static async Task<T> RunAsync<T>(string tool, Func<CommandTask<T>> run)
    {
        try
        {
            return await run();
        }
        catch (Win32Exception ex)
        {
            throw new BackupFailedException(
                $"{tool} isn't installed. The FinTrack image has it; running elsewhere, install PostgreSQL 18's " +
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
