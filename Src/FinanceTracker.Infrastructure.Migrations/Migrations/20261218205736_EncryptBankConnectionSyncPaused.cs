using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// Whether a bank connection's sync is paused is encrypted like the rest of it. The column becomes text here, and
/// startup encrypts the plain values in place before it re-tags the rows. Row integrity tags cover encrypted values, so
/// the table's tags are cleared.
/// </summary>
public partial class _20261218205736_EncryptBankConnectionSyncPaused : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "SyncPaused",
            table: "BankConnections",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.Sql("""UPDATE "BankConnections" SET "IntegrityTag" = NULL;""");
    }

    /// <summary>
    /// Not supported, the encrypted values can't be read here.
    /// </summary>
    /// <param name="migrationBuilder">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException(
            "An encrypted column can't be turned back into a plain one. Restore a backup taken before this migration.");
}
