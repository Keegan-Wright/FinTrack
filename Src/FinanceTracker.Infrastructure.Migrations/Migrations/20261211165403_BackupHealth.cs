using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// How scheduled backups are going, one row. The last check of the newest backup and since when backups have needed
/// attention, so admins are told once until they work again.
/// </summary>
public partial class _20261211165403_BackupHealth : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BackupHealth",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                FailingSince = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Problem = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CheckedBackup = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CheckPassed = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackupHealth", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BackupHealth");
    }
}
