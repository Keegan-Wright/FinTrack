using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// The scheduled backup's settings, one row for the instance, its zip password encrypted and the row tagged under the
/// backup key ring.
/// </summary>
public partial class _20261211151758_BackupSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BackupSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Password = table.Column<string>(type: "text", nullable: false),
                Tag = table.Column<string>(type: "text", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackupSettings", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BackupSettings");
    }
}
