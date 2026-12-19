using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// One-off budgets. Their days, total and whether they keep their spending out of monthly budgets, all encrypted and
/// null for a monthly budget, and the savings goal one is saved up for in. Nullable, so rows tagged before keep their
/// integrity tags.
/// </summary>
public partial class _20261218214038_OneOffBudgets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "OneOff_CountsFrom",
            table: "Budgets",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OneOff_EndsOn",
            table: "Budgets",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OneOff_KeepsOutOfMonthly",
            table: "Budgets",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OneOff_StartsOn",
            table: "Budgets",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OneOff_Total",
            table: "Budgets",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "SavingsGoalId",
            table: "Budgets",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Budgets_SavingsGoalId",
            table: "Budgets",
            column: "SavingsGoalId");

        migrationBuilder.AddForeignKey(
            name: "FK_Budgets_SavingsGoals_SavingsGoalId",
            table: "Budgets",
            column: "SavingsGoalId",
            principalTable: "SavingsGoals",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Budgets_SavingsGoals_SavingsGoalId",
            table: "Budgets");

        migrationBuilder.DropIndex(
            name: "IX_Budgets_SavingsGoalId",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "OneOff_CountsFrom",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "OneOff_EndsOn",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "OneOff_KeepsOutOfMonthly",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "OneOff_StartsOn",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "OneOff_Total",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "SavingsGoalId",
            table: "Budgets");
    }
}
