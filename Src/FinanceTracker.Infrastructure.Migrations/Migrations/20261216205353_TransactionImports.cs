using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261216205353_TransactionImports : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ImportId",
            table: "BankTransactions",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "TransactionImports",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                FileName = table.Column<string>(type: "text", nullable: false),
                From = table.Column<string>(type: "text", nullable: false),
                To = table.Column<string>(type: "text", nullable: false),
                TransactionCount = table.Column<string>(type: "text", nullable: false),
                ReadAs = table.Column<string>(type: "text", nullable: true),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TransactionImports", x => x.Id);
                table.ForeignKey(
                    name: "FK_TransactionImports_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TransactionImports_BankAccounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "BankAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BankTransactions_ImportId",
            table: "BankTransactions",
            column: "ImportId");

        migrationBuilder.CreateIndex(
            name: "IX_TransactionImports_AccountId",
            table: "TransactionImports",
            column: "AccountId");

        migrationBuilder.CreateIndex(
            name: "IX_TransactionImports_UserId",
            table: "TransactionImports",
            column: "UserId");

        migrationBuilder.AddForeignKey(
            name: "FK_BankTransactions_TransactionImports_ImportId",
            table: "BankTransactions",
            column: "ImportId",
            principalTable: "TransactionImports",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_BankTransactions_TransactionImports_ImportId",
            table: "BankTransactions");

        migrationBuilder.DropTable(
            name: "TransactionImports");

        migrationBuilder.DropIndex(
            name: "IX_BankTransactions_ImportId",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "ImportId",
            table: "BankTransactions");
    }
}
