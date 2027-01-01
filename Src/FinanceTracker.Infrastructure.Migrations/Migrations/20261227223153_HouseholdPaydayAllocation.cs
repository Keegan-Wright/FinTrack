using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261227223153_HouseholdPaydayAllocation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IsShownToPayers",
            table: "PaydayAllocations",
            type: "text",
            nullable: false,
            defaultValue: "false");

        migrationBuilder.AddColumn<string>(
            name: "Payers",
            table: "PaydayAllocations",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "Sharing",
            table: "PaydayAllocations",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "People",
            table: "PaydayAllocationMonths",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "Transfers",
            table: "PaydayAllocationMonths",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");

        // The next start encrypts the new column, then tags the rows again
        migrationBuilder.Sql("""UPDATE "PaydayAllocations" SET "IntegrityTag" = NULL;""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsShownToPayers",
            table: "PaydayAllocations");

        migrationBuilder.DropColumn(
            name: "Payers",
            table: "PaydayAllocations");

        migrationBuilder.DropColumn(
            name: "Sharing",
            table: "PaydayAllocations");

        migrationBuilder.DropColumn(
            name: "People",
            table: "PaydayAllocationMonths");

        migrationBuilder.DropColumn(
            name: "Transfers",
            table: "PaydayAllocationMonths");

        migrationBuilder.Sql("""UPDATE "PaydayAllocations" SET "IntegrityTag" = NULL;""");
    }
}
