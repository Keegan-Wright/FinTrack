using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Ai.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129200038_AiConversations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Conversations",
            schema: "ai",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Conversations", x => new { x.UserId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "Messages",
            schema: "ai",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                SaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Provider = table.Column<string>(type: "text", nullable: true),
                Model = table.Column<string>(type: "text", nullable: true),
                State = table.Column<string>(type: "text", nullable: true),
                IntegrityTag = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Messages", x => new { x.UserId, x.ConversationId, x.Position });
                table.ForeignKey(
                    name: "FK_Messages_Conversations_UserId_ConversationId",
                    columns: x => new { x.UserId, x.ConversationId },
                    principalSchema: "ai",
                    principalTable: "Conversations",
                    principalColumns: new[] { "UserId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_UserId_UpdatedAt",
            schema: "ai",
            table: "Conversations",
            columns: new[] { "UserId", "UpdatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Messages",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "Conversations",
            schema: "ai");
    }
}
