using System.Runtime.InteropServices;
using FinanceTracker.Domain.Common;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// SQLite databases held in memory only, as another app's file and what's written for one are the user's money and
/// never belong on the server's disk.
/// </summary>
internal static class MemoryDatabase
{
    /// <summary>
    /// The start of every SQLite file.
    /// </summary>
    private static readonly byte[] Header = "SQLite format 3\0"u8.ToArray();

    /// <summary>
    /// Where the header says whether the file has a write-ahead log beside it, for writing then for reading.
    /// </summary>
    private const int WriteVersionAt = 18;

    /// <summary>
    /// The header value for a file on its own.
    /// </summary>
    private const byte OnItsOwn = 1;

    /// <summary>
    /// How big a header is.
    /// </summary>
    private const int HeaderSize = 100;

    /// <summary>
    /// An empty database.
    /// </summary>
    public static SqliteConnection Create()
    {
        SqliteConnection connection = new("Data Source=:memory:;Pooling=False");
        connection.Open();

        return connection;
    }

    /// <summary>
    /// Opens a file's content to read only. Nothing in its schema is trusted to run anything.
    /// </summary>
    /// <param name="content">The file's content.</param>
    /// <exception cref="DomainRuleException">It isn't a SQLite file.</exception>
    public static SqliteConnection Open(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (content.Length < HeaderSize || !content.AsSpan(0, Header.Length).SequenceEqual(Header))
        {
            throw new DomainRuleException("The budget file inside the zip can't be read.");
        }

        SqliteConnection connection = Create();

        try
        {
            Load(connection, content);

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA trusted_schema = OFF; PRAGMA cell_size_check = ON;";
            command.ExecuteNonQuery();

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The database as a file's content.
    /// </summary>
    /// <param name="connection">The database.</param>
    public static byte[] Save(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        IntPtr data = raw.sqlite3_serialize(connection.Handle, "main", out long size, 0);

        if (data == IntPtr.Zero)
        {
            throw new InvalidOperationException("The database couldn't be written.");
        }

        try
        {
            byte[] content = new byte[size];
            Marshal.Copy(data, content, 0, content.Length);

            return content;
        }
        finally
        {
            raw.sqlite3_free(data);
        }
    }

    /// <summary>
    /// Fills an empty database with a file's content, in memory SQLite owns and frees with the connection.
    /// </summary>
    /// <param name="connection">The database.</param>
    /// <param name="content">The file's content.</param>
    private static void Load(SqliteConnection connection, byte[] content)
    {
        IntPtr memory = raw.sqlite3_malloc64(content.Length);

        if (memory == IntPtr.Zero)
        {
            throw new InvalidOperationException("There isn't enough memory to read the budget file.");
        }

        Marshal.Copy(content, 0, memory, content.Length);

        // A file kept with a write-ahead log says so, and can't be opened from memory until it doesn't
        Marshal.WriteByte(memory, WriteVersionAt, OnItsOwn);
        Marshal.WriteByte(memory, WriteVersionAt + 1, OnItsOwn);

        int result = raw.sqlite3_deserialize(connection.Handle, "main", memory, content.Length, content.Length,
            raw.SQLITE_DESERIALIZE_FREEONCLOSE | raw.SQLITE_DESERIALIZE_READONLY);

        SqliteException.ThrowExceptionForRC(result, connection.Handle);
    }
}
