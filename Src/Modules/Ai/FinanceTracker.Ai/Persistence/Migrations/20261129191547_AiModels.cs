using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Ai.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129191547_AiModels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Model",
            schema: "ai",
            table: "UserSettings",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "AllowedModels",
            schema: "ai",
            columns: table => new
            {
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AllowedModels", x => x.Name);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AllowedModels",
            schema: "ai");

        migrationBuilder.DropColumn(
            name: "Model",
            schema: "ai",
            table: "UserSettings");
    }
}
