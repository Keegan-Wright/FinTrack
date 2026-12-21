using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261221110520_AssetRunningCosts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "AssetId",
            table: "Bills",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AssetPayment_Kind",
            table: "BankTransactions",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OwnedSince",
            table: "Assets",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Bills_AssetId",
            table: "Bills",
            column: "AssetId");

        migrationBuilder.AddForeignKey(
            name: "FK_Bills_Assets_AssetId",
            table: "Bills",
            column: "AssetId",
            principalTable: "Assets",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);


        migrationBuilder.Sql("""
            UPDATE "BankTransactions"
            SET "AssetPayment_Kind" = 'Value', "IntegrityTag" = NULL
            WHERE "AssetPayment_Source" IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bills_Assets_AssetId",
            table: "Bills");

        migrationBuilder.DropIndex(
            name: "IX_Bills_AssetId",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "AssetId",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "AssetPayment_Kind",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "OwnedSince",
            table: "Assets");
    }
}
