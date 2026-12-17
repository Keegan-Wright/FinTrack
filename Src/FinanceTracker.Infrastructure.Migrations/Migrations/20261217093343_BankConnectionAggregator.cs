using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261217093343_BankConnectionAggregator : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Aggregator",
            table: "BankConnections",
            type: "text",
            nullable: false,
            defaultValue: "TrueLayer");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Aggregator",
            table: "BankConnections");
    }
}
