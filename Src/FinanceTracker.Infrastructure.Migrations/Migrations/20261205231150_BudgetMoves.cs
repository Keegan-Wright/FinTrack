using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261205231150_BudgetMoves : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BudgetMoves",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MonthStart = table.Column<string>(type: "text", nullable: false),
                FromBudgetId = table.Column<Guid>(type: "uuid", nullable: false),
                ToBudgetId = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<string>(type: "text", nullable: false),
                Note = table.Column<string>(type: "text", nullable: true),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BudgetMoves", x => x.Id);
                table.ForeignKey(
                    name: "FK_BudgetMoves_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BudgetMoves_Budgets_FromBudgetId",
                    column: x => x.FromBudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BudgetMoves_Budgets_ToBudgetId",
                    column: x => x.ToBudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BudgetMoves_FromBudgetId",
            table: "BudgetMoves",
            column: "FromBudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_BudgetMoves_ToBudgetId",
            table: "BudgetMoves",
            column: "ToBudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_BudgetMoves_UserId",
            table: "BudgetMoves",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BudgetMoves");
    }
}
