using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261209150224_AssetPayments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "AssetPayment_AssetId",
            table: "BankTransactions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "AssetPayment_DecidedAt",
            table: "BankTransactions",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "AssetPayment_RuleId",
            table: "BankTransactions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AssetPayment_Source",
            table: "BankTransactions",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_BankTransactions_AssetPayment_AssetId",
            table: "BankTransactions",
            column: "AssetPayment_AssetId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_BankTransactions_AssetPayment_AssetId",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "AssetPayment_AssetId",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "AssetPayment_DecidedAt",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "AssetPayment_RuleId",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "AssetPayment_Source",
            table: "BankTransactions");
    }
}
