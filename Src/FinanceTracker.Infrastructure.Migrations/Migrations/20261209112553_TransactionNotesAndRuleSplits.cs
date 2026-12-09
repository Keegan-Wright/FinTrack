using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261209112553_TransactionNotesAndRuleSplits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Note",
            table: "BankTransactions",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "NoteRuleId",
            table: "BankTransactions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "NoteSetByUser",
            table: "BankTransactions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "SplitRuleId",
            table: "BankTransactions",
            type: "uuid",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Note",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "NoteRuleId",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "NoteSetByUser",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "SplitRuleId",
            table: "BankTransactions");
    }
}
