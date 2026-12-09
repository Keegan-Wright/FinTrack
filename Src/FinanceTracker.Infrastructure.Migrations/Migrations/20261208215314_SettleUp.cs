using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261208215314_SettleUp : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DismissedSettlementPayments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DismissedSettlementPayments", x => x.Id);
                table.ForeignKey(
                    name: "FK_DismissedSettlementPayments_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Settlements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                HouseholdMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                Direction = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<string>(type: "text", nullable: false),
                SettledOn = table.Column<string>(type: "text", nullable: false),
                TransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                Note = table.Column<string>(type: "text", nullable: true),
                Automatic = table.Column<bool>(type: "boolean", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Settlements", x => x.Id);
                table.ForeignKey(
                    name: "FK_Settlements_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Settlements_HouseholdMembers_HouseholdMemberId",
                    column: x => x.HouseholdMemberId,
                    principalTable: "HouseholdMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SharingActivities",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                Thing = table.Column<int>(type: "integer", nullable: false),
                ThingId = table.Column<Guid>(type: "uuid", nullable: false),
                Change = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SharingActivities", x => x.Id);
                table.ForeignKey(
                    name: "FK_SharingActivities_AspNetUsers_ActorId",
                    column: x => x.ActorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SharingActivities_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DismissedSettlementPayments_UserId_TransactionId",
            table: "DismissedSettlementPayments",
            columns: new[] { "UserId", "TransactionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Settlements_HouseholdMemberId",
            table: "Settlements",
            column: "HouseholdMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_Settlements_UserId",
            table: "Settlements",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_SharingActivities_ActorId",
            table: "SharingActivities",
            column: "ActorId");

        migrationBuilder.CreateIndex(
            name: "IX_SharingActivities_At",
            table: "SharingActivities",
            column: "At");

        migrationBuilder.CreateIndex(
            name: "IX_SharingActivities_UserId_At",
            table: "SharingActivities",
            columns: new[] { "UserId", "At" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DismissedSettlementPayments");

        migrationBuilder.DropTable(
            name: "Settlements");

        migrationBuilder.DropTable(
            name: "SharingActivities");
    }
}
