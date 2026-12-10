using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261209163758_Mortgages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DealEndsOn",
            table: "Debts",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsMortgage",
            table: "Debts",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "PropertyId",
            table: "Debts",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Debts_PropertyId",
            table: "Debts",
            column: "PropertyId");

        migrationBuilder.AddForeignKey(
            name: "FK_Debts_Assets_PropertyId",
            table: "Debts",
            column: "PropertyId",
            principalTable: "Assets",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Debts_Assets_PropertyId",
            table: "Debts");

        migrationBuilder.DropIndex(
            name: "IX_Debts_PropertyId",
            table: "Debts");

        migrationBuilder.DropColumn(
            name: "DealEndsOn",
            table: "Debts");

        migrationBuilder.DropColumn(
            name: "IsMortgage",
            table: "Debts");

        migrationBuilder.DropColumn(
            name: "PropertyId",
            table: "Debts");
    }
}
