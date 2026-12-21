using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261221143833_NetWorthProjection : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AddedEachMonth",
            table: "Assets",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ProjectionSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BornIn = table.Column<string>(type: "text", nullable: true),
                TargetAge = table.Column<string>(type: "text", nullable: false),
                Inflation = table.Column<string>(type: "text", nullable: false),
                MonthlySaving = table.Column<string>(type: "text", nullable: true),
                AddFreedPayments = table.Column<string>(type: "text", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                GrowthRates_Cash = table.Column<string>(type: "text", nullable: true),
                GrowthRates_Investments = table.Column<string>(type: "text", nullable: true),
                GrowthRates_Other = table.Column<string>(type: "text", nullable: true),
                GrowthRates_Pension = table.Column<string>(type: "text", nullable: true),
                GrowthRates_Property = table.Column<string>(type: "text", nullable: true),
                GrowthRates_Vehicle = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectionSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectionSettings_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ProjectionSettings_UserId",
            table: "ProjectionSettings",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ProjectionSettings");

        migrationBuilder.DropColumn(
            name: "AddedEachMonth",
            table: "Assets");
    }
}
