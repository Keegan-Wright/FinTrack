using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261221172115_Renewals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "TransactionId",
            table: "Documents",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AddColumn<Guid>(
            name: "RenewalId",
            table: "Documents",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Renewals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Provider = table.Column<string>(type: "text", nullable: true),
                Reference = table.Column<string>(type: "text", nullable: true),
                Notes = table.Column<string>(type: "text", nullable: true),
                RenewsOn = table.Column<string>(type: "text", nullable: false),
                RenewEveryMonths = table.Column<string>(type: "text", nullable: false),
                RemindDaysBefore = table.Column<string>(type: "text", nullable: false),
                BillId = table.Column<Guid>(type: "uuid", nullable: true),
                AssetId = table.Column<Guid>(type: "uuid", nullable: true),
                BelongsToHouseholdMemberId = table.Column<Guid>(type: "uuid", nullable: true),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                History = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Renewals", x => x.Id);
                table.ForeignKey(
                    name: "FK_Renewals_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Renewals_Assets_AssetId",
                    column: x => x.AssetId,
                    principalTable: "Assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Renewals_Bills_BillId",
                    column: x => x.BillId,
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Renewals_HouseholdMembers_BelongsToHouseholdMemberId",
                    column: x => x.BelongsToHouseholdMemberId,
                    principalTable: "HouseholdMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Documents_RenewalId",
            table: "Documents",
            column: "RenewalId");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Documents_TransactionOrRenewal",
            table: "Documents",
            sql: "(\"TransactionId\" IS NULL) <> (\"RenewalId\" IS NULL)");

        migrationBuilder.CreateIndex(
            name: "IX_Renewals_AssetId",
            table: "Renewals",
            column: "AssetId");

        migrationBuilder.CreateIndex(
            name: "IX_Renewals_BelongsToHouseholdMemberId",
            table: "Renewals",
            column: "BelongsToHouseholdMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_Renewals_BillId",
            table: "Renewals",
            column: "BillId");

        migrationBuilder.CreateIndex(
            name: "IX_Renewals_UserId",
            table: "Renewals",
            column: "UserId");

        migrationBuilder.AddForeignKey(
            name: "FK_Documents_Renewals_RenewalId",
            table: "Documents",
            column: "RenewalId",
            principalTable: "Renewals",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Documents_Renewals_RenewalId",
            table: "Documents");

        migrationBuilder.DropTable(
            name: "Renewals");

        migrationBuilder.DropIndex(
            name: "IX_Documents_RenewalId",
            table: "Documents");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Documents_TransactionOrRenewal",
            table: "Documents");

        migrationBuilder.DropColumn(
            name: "RenewalId",
            table: "Documents");

        migrationBuilder.AlterColumn<Guid>(
            name: "TransactionId",
            table: "Documents",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);
    }
}
