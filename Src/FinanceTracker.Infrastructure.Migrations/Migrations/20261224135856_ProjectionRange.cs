using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261224135856_ProjectionRange : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "GoalAge",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "GoalAmount",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "GoalLeavesHomeOut",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Swings_Cash",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Swings_Investments",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Swings_Other",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Swings_Pension",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Swings_Property",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Swings_Vehicle",
            table: "ProjectionSettings",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Withdrawals",
            table: "ProjectionSettings",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "GoalAge",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "GoalAmount",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "GoalLeavesHomeOut",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "Swings_Cash",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "Swings_Investments",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "Swings_Other",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "Swings_Pension",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "Swings_Property",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "Swings_Vehicle",
            table: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "Withdrawals",
            table: "ProjectionSettings");
    }
}
