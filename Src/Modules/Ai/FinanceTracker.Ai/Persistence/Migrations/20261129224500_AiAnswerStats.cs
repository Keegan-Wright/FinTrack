using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Ai.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129224500_AiAnswerStats : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DurationMilliseconds",
            schema: "ai",
            table: "Messages",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TokensRead",
            schema: "ai",
            table: "Messages",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TokensWritten",
            schema: "ai",
            table: "Messages",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DurationMilliseconds",
            schema: "ai",
            table: "Messages");

        migrationBuilder.DropColumn(
            name: "TokensRead",
            schema: "ai",
            table: "Messages");

        migrationBuilder.DropColumn(
            name: "TokensWritten",
            schema: "ai",
            table: "Messages");
    }
}
