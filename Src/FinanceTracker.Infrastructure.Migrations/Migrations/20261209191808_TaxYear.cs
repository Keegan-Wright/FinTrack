using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261209191808_TaxYear : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "InterestChosen",
            table: "BankTransactions",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "IsaChosen",
            table: "BankAccounts",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "TaxYearSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                IsaAllowance = table.Column<string>(type: "text", nullable: false),
                SavingsAllowance = table.Column<string>(type: "text", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaxYearSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_TaxYearSettings_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TaxYearSettings_UserId",
            table: "TaxYearSettings",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TaxYearSettings");

        migrationBuilder.DropColumn(
            name: "InterestChosen",
            table: "BankTransactions");

        migrationBuilder.DropColumn(
            name: "IsaChosen",
            table: "BankAccounts");
    }
}
