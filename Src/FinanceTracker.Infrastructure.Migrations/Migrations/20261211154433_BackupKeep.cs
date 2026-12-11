using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// How many scheduled backups are kept, a week's worth to start. The row's tag now covers it, so a row saved before
/// is refused until the password is saved again, which only a developer trying the first phase could have.
/// </summary>
public partial class _20261211154433_BackupKeep : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Keep",
            table: "BackupSettings",
            type: "integer",
            nullable: false,
            defaultValue: 7);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Keep",
            table: "BackupSettings");
    }
}
