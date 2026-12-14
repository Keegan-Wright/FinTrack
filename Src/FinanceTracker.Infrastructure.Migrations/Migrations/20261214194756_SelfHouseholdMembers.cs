using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// Whether a member's income follows pay and flags the current user
/// </summary>
public partial class _20261214194756_SelfHouseholdMembers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IncomeFollowsPay",
            table: "HouseholdMembers",
            type: "text",
            nullable: false,
            defaultValue: "false");

        migrationBuilder.AddColumn<bool>(
            name: "IsSelf",
            table: "HouseholdMembers",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_HouseholdMembers_Self",
            table: "HouseholdMembers",
            column: "UserId",
            unique: true,
            filter: "\"IsSelf\"");

        migrationBuilder.Sql("""UPDATE "HouseholdMembers" SET "IntegrityTag" = NULL;""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_HouseholdMembers_Self",
            table: "HouseholdMembers");

        migrationBuilder.DropColumn(
            name: "IncomeFollowsPay",
            table: "HouseholdMembers");

        migrationBuilder.DropColumn(
            name: "IsSelf",
            table: "HouseholdMembers");
    }
}
