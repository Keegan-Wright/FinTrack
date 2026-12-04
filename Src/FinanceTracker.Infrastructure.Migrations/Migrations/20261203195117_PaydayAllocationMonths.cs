using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261203195117_PaydayAllocationMonths : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PaydayAllocationMonths",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PayDay = table.Column<string>(type: "text", nullable: false),
                NextPayDay = table.Column<string>(type: "text", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Amount = table.Column<string>(type: "text", nullable: false),
                IsExpected = table.Column<string>(type: "text", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                KeyBlindIndex = table.Column<string>(type: "text", nullable: false),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                Lines = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaydayAllocationMonths", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaydayAllocationMonths_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PaydayAllocationMonths_UserId_KeyBlindIndex",
            table: "PaydayAllocationMonths",
            columns: new[] { "UserId", "KeyBlindIndex" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PaydayAllocationMonths");
    }
}
