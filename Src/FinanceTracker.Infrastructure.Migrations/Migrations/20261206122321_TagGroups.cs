using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261206122321_TagGroups : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Group",
            table: "CustomClassifications",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "TagGroupSplits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Needs = table.Column<string>(type: "text", nullable: false),
                Wants = table.Column<string>(type: "text", nullable: false),
                Savings = table.Column<string>(type: "text", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TagGroupSplits", x => x.Id);
                table.ForeignKey(
                    name: "FK_TagGroupSplits_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TagGroupSplits_UserId",
            table: "TagGroupSplits",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TagGroupSplits");

        migrationBuilder.DropColumn(
            name: "Group",
            table: "CustomClassifications");
    }
}
