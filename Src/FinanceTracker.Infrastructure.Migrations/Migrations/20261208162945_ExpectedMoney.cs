using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261208162945_ExpectedMoney : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ExpectedMoney",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                Paid = table.Column<string>(type: "text", nullable: false),
                PaidOn = table.Column<string>(type: "text", nullable: false),
                Amount = table.Column<string>(type: "text", nullable: false),
                From = table.Column<string>(type: "text", nullable: true),
                DueOn = table.Column<string>(type: "text", nullable: false),
                BackOn = table.Column<string>(type: "text", nullable: true),
                BackTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExpectedMoney", x => x.Id);
                table.ForeignKey(
                    name: "FK_ExpectedMoney_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ExpectedMoney_TransactionId",
            table: "ExpectedMoney",
            column: "TransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_ExpectedMoney_UserId",
            table: "ExpectedMoney",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ExpectedMoney");
    }
}
