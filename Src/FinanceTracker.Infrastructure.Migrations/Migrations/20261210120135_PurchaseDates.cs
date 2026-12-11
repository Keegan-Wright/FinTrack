using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261210120135_PurchaseDates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ReturnBy",
            table: "BankTransactions",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "WarrantyUntil",
            table: "BankTransactions",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ReturnBy",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "WarrantyUntil",
            table: "BankTransactions");
    }
}
