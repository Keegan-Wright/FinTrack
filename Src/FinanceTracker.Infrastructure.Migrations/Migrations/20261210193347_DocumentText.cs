using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261210193347_DocumentText : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Text",
            table: "Documents",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TextReadAt",
            table: "Documents",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Text",
            table: "Documents");

        migrationBuilder.DropColumn(
            name: "TextReadAt",
            table: "Documents");
    }
}
