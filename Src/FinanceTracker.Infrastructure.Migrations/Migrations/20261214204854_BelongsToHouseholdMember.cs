using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// Who in the household a bill, asset, debt, budget, savings goal or transaction belongs to. Empty for all, as each
/// starts as the household's as a whole.
/// </summary>
public partial class _20261214204854_BelongsToHouseholdMember : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "BelongingRuleId",
            table: "BankTransactions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "BelongingSetByUser",
            table: "BankTransactions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "BelongsToHouseholdMemberId",
            table: "SavingsGoals",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "BelongsToHouseholdMemberId",
            table: "Debts",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "BelongsToHouseholdMemberId",
            table: "Budgets",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "BelongsToHouseholdMemberId",
            table: "Bills",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "BelongsToHouseholdMemberId",
            table: "BankTransactions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "BelongsToHouseholdMemberId",
            table: "Assets",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_SavingsGoals_BelongsToHouseholdMemberId",
            table: "SavingsGoals",
            column: "BelongsToHouseholdMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_Debts_BelongsToHouseholdMemberId",
            table: "Debts",
            column: "BelongsToHouseholdMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_Budgets_BelongsToHouseholdMemberId",
            table: "Budgets",
            column: "BelongsToHouseholdMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_Bills_BelongsToHouseholdMemberId",
            table: "Bills",
            column: "BelongsToHouseholdMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_BankTransactions_BelongsToHouseholdMemberId",
            table: "BankTransactions",
            column: "BelongsToHouseholdMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_Assets_BelongsToHouseholdMemberId",
            table: "Assets",
            column: "BelongsToHouseholdMemberId");

        migrationBuilder.AddForeignKey(
            name: "FK_Assets_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Assets",
            column: "BelongsToHouseholdMemberId",
            principalTable: "HouseholdMembers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_BankTransactions_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "BankTransactions",
            column: "BelongsToHouseholdMemberId",
            principalTable: "HouseholdMembers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_Bills_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Bills",
            column: "BelongsToHouseholdMemberId",
            principalTable: "HouseholdMembers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_Budgets_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Budgets",
            column: "BelongsToHouseholdMemberId",
            principalTable: "HouseholdMembers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_Debts_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Debts",
            column: "BelongsToHouseholdMemberId",
            principalTable: "HouseholdMembers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_SavingsGoals_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "SavingsGoals",
            column: "BelongsToHouseholdMemberId",
            principalTable: "HouseholdMembers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BelongingRuleId",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "BelongingSetByUser",
            table: "BankTransactions");

        migrationBuilder.DropForeignKey(
            name: "FK_Assets_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Assets");

        migrationBuilder.DropForeignKey(
            name: "FK_BankTransactions_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "BankTransactions");

        migrationBuilder.DropForeignKey(
            name: "FK_Bills_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Bills");

        migrationBuilder.DropForeignKey(
            name: "FK_Budgets_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Budgets");

        migrationBuilder.DropForeignKey(
            name: "FK_Debts_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "Debts");

        migrationBuilder.DropForeignKey(
            name: "FK_SavingsGoals_HouseholdMembers_BelongsToHouseholdMemberId",
            table: "SavingsGoals");

        migrationBuilder.DropIndex(
            name: "IX_SavingsGoals_BelongsToHouseholdMemberId",
            table: "SavingsGoals");

        migrationBuilder.DropIndex(
            name: "IX_Debts_BelongsToHouseholdMemberId",
            table: "Debts");

        migrationBuilder.DropIndex(
            name: "IX_Budgets_BelongsToHouseholdMemberId",
            table: "Budgets");

        migrationBuilder.DropIndex(
            name: "IX_Bills_BelongsToHouseholdMemberId",
            table: "Bills");

        migrationBuilder.DropIndex(
            name: "IX_BankTransactions_BelongsToHouseholdMemberId",
            table: "BankTransactions");

        migrationBuilder.DropIndex(
            name: "IX_Assets_BelongsToHouseholdMemberId",
            table: "Assets");

        migrationBuilder.DropColumn(
            name: "BelongsToHouseholdMemberId",
            table: "SavingsGoals");

        migrationBuilder.DropColumn(
            name: "BelongsToHouseholdMemberId",
            table: "Debts");

        migrationBuilder.DropColumn(
            name: "BelongsToHouseholdMemberId",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "BelongsToHouseholdMemberId",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "BelongsToHouseholdMemberId",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "BelongsToHouseholdMemberId",
            table: "Assets");
    }
}
