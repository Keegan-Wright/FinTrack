using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// Household incomes are monthly again, so their column is renamed. Row integrity tags cover values by property name,
/// so the members' tags are cleared and startup tags them again under the new name.
/// </summary>
public partial class _20261203134048_HouseholdMonthlyIncome : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "Income",
            table: "HouseholdMembers",
            newName: "MonthlyIncome");

        migrationBuilder.Sql("""UPDATE "HouseholdMembers" SET "IntegrityTag" = NULL;""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "MonthlyIncome",
            table: "HouseholdMembers",
            newName: "Income");

        migrationBuilder.Sql("""UPDATE "HouseholdMembers" SET "IntegrityTag" = NULL;""");
    }
}
