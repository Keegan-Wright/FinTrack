using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261209225820_IsaAssets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IsaChosen",
            table: "Assets",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "IsaPaidElsewhere",
            table: "Assets",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsaChosen",
            table: "Assets");

        migrationBuilder.DropColumn(
            name: "IsaPaidElsewhere",
            table: "Assets");
    }
}
