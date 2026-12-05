using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261205130109_BillPriceHistoryAndYearlyCosts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ContractEndsOn",
            table: "Bills",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PriceChanges",
            table: "Bills",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<bool>(
            name: "PriceHistoryRebuilt",
            table: "Bills",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "SavingsGoalId",
            table: "Bills",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TrialEndsOn",
            table: "Bills",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Bills_SavingsGoalId",
            table: "Bills",
            column: "SavingsGoalId");

        migrationBuilder.AddForeignKey(
            name: "FK_Bills_SavingsGoals_SavingsGoalId",
            table: "Bills",
            column: "SavingsGoalId",
            principalTable: "SavingsGoals",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bills_SavingsGoals_SavingsGoalId",
            table: "Bills");

        migrationBuilder.DropIndex(
            name: "IX_Bills_SavingsGoalId",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "ContractEndsOn",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "PriceChanges",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "PriceHistoryRebuilt",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "SavingsGoalId",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "TrialEndsOn",
            table: "Bills");
    }
}
