using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// A connection's consent and tokens move to a BankAuthorisation per aggregator, and an account's id to a
/// BankAccountLink per aggregator. Every connection so far went through TrueLayer, so each gets one TrueLayer
/// authorisation and each account one TrueLayer link. Encrypted values are copied as they are, the key is the same.
/// The connections lose covered columns and the tokens change parent, so their integrity tags are cleared, as are the
/// new rows', and startup tags them all again.
/// </summary>
public partial class _20261217113243_BankAuthorisations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AccessTokens_BankConnections_ConnectionId",
            table: "AccessTokens");

        migrationBuilder.CreateTable(
            name: "BankAuthorisations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Aggregator = table.Column<string>(type: "text", nullable: false),
                ExternalProviderId = table.Column<string>(type: "text", nullable: false),
                AccessCode = table.Column<string>(type: "text", nullable: false),
                Scopes = table.Column<string>(type: "text", nullable: false),
                ConsentGrantedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ConsentExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                ExternalProviderIdBlindIndex = table.Column<string>(type: "text", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BankAuthorisations", x => x.Id);
                table.ForeignKey(
                    name: "FK_BankAuthorisations_BankConnections_ConnectionId",
                    column: x => x.ConnectionId,
                    principalTable: "BankConnections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BankAccountLinks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Aggregator = table.Column<string>(type: "text", nullable: false),
                ExternalId = table.Column<string>(type: "text", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                IntegrityTag = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Updated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BankAccountLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_BankAccountLinks_BankAccounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "BankAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Each connection's consent becomes its one authorisation, through the aggregator it went through
        migrationBuilder.Sql("""
                             INSERT INTO "BankAuthorisations" ("Id", "Aggregator", "ExternalProviderId",
                                 "AccessCode", "Scopes", "ConsentGrantedAt", "ConsentExpiresAt", "ConnectionId",
                                 "ExternalProviderIdBlindIndex", "IntegrityTag", "Created", "Updated")
                             SELECT gen_random_uuid(), "Aggregator", "ExternalProviderId", "AccessCode", "Scopes",
                                 "ConsentGrantedAt", "ConsentExpiresAt", "Id", "ExternalProviderIdBlindIndex", NULL,
                                 "Created", "Updated"
                             FROM "BankConnections";
                             """);

        // Each token moves from its connection to that connection's authorisation
        migrationBuilder.RenameColumn(
            name: "ConnectionId",
            table: "AccessTokens",
            newName: "AuthorisationId");

        migrationBuilder.RenameIndex(
            name: "IX_AccessTokens_ConnectionId",
            table: "AccessTokens",
            newName: "IX_AccessTokens_AuthorisationId");

        migrationBuilder.Sql("""
                             UPDATE "AccessTokens" AS t
                             SET "AuthorisationId" = a."Id", "IntegrityTag" = NULL
                             FROM "BankAuthorisations" AS a
                             WHERE a."ConnectionId" = t."AuthorisationId";
                             """);

        // Each account's id was TrueLayer's, and so were its transactions
        migrationBuilder.AddColumn<string>(
            name: "TransactionsSyncedThrough",
            table: "BankAccounts",
            type: "text",
            nullable: true);

        migrationBuilder.Sql("""
                             INSERT INTO "BankAccountLinks" ("Id", "Aggregator", "ExternalId", "AccountId",
                                 "IntegrityTag", "Created", "Updated")
                             SELECT gen_random_uuid(), 'TrueLayer', "ExternalId", "Id", NULL, "Created", NULL
                             FROM "BankAccounts";

                             UPDATE "BankAccounts" SET "TransactionsSyncedThrough" = 'TrueLayer';
                             """);

        migrationBuilder.DropIndex(
            name: "IX_BankConnections_UserId_ExternalProviderIdBlindIndex",
            table: "BankConnections");

        migrationBuilder.DropIndex(
            name: "IX_BankAccounts_ConnectionId_ExternalId",
            table: "BankAccounts");

        migrationBuilder.DropColumn(
            name: "AccessCode",
            table: "BankConnections");

        migrationBuilder.DropColumn(
            name: "ConsentExpiresAt",
            table: "BankConnections");

        migrationBuilder.DropColumn(
            name: "ConsentGrantedAt",
            table: "BankConnections");

        migrationBuilder.DropColumn(
            name: "ExternalProviderId",
            table: "BankConnections");

        migrationBuilder.DropColumn(
            name: "ExternalProviderIdBlindIndex",
            table: "BankConnections");

        migrationBuilder.DropColumn(
            name: "Scopes",
            table: "BankConnections");

        migrationBuilder.DropColumn(
            name: "ExternalId",
            table: "BankAccounts");

        migrationBuilder.RenameColumn(
            name: "Aggregator",
            table: "BankConnections",
            newName: "SyncsThrough");

        // The connections no longer hold what their tags covered
        migrationBuilder.Sql("""UPDATE "BankConnections" SET "IntegrityTag" = NULL;""");

        migrationBuilder.CreateIndex(
            name: "IX_BankConnections_UserId",
            table: "BankConnections",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_BankAccounts_ConnectionId",
            table: "BankAccounts",
            column: "ConnectionId");

        migrationBuilder.CreateIndex(
            name: "IX_BankAccountLinks_AccountId_Aggregator",
            table: "BankAccountLinks",
            columns: new[] { "AccountId", "Aggregator" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BankAuthorisations_ConnectionId_Aggregator",
            table: "BankAuthorisations",
            columns: new[] { "ConnectionId", "Aggregator" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_AccessTokens_BankAuthorisations_AuthorisationId",
            table: "AccessTokens",
            column: "AuthorisationId",
            principalTable: "BankAuthorisations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Puts back each connection's consent from the authorisation it syncs through, and each account's id from its
    /// link with that aggregator. The other authorisations, their tokens and links are lost.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AccessTokens_BankAuthorisations_AuthorisationId",
            table: "AccessTokens");

        migrationBuilder.DropIndex(
            name: "IX_BankConnections_UserId",
            table: "BankConnections");

        migrationBuilder.DropIndex(
            name: "IX_BankAccounts_ConnectionId",
            table: "BankAccounts");

        migrationBuilder.RenameColumn(
            name: "SyncsThrough",
            table: "BankConnections",
            newName: "Aggregator");

        migrationBuilder.AddColumn<string>(
            name: "AccessCode",
            table: "BankConnections",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<DateTime>(
            name: "ConsentExpiresAt",
            table: "BankConnections",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

        migrationBuilder.AddColumn<DateTime>(
            name: "ConsentGrantedAt",
            table: "BankConnections",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

        migrationBuilder.AddColumn<string>(
            name: "ExternalProviderId",
            table: "BankConnections",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "ExternalProviderIdBlindIndex",
            table: "BankConnections",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Scopes",
            table: "BankConnections",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "ExternalId",
            table: "BankAccounts",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql("""
                             UPDATE "BankConnections" AS c
                             SET "AccessCode" = a."AccessCode", "ConsentExpiresAt" = a."ConsentExpiresAt",
                                 "ConsentGrantedAt" = a."ConsentGrantedAt",
                                 "ExternalProviderId" = a."ExternalProviderId",
                                 "ExternalProviderIdBlindIndex" = a."ExternalProviderIdBlindIndex",
                                 "Scopes" = a."Scopes", "IntegrityTag" = NULL
                             FROM "BankAuthorisations" AS a
                             WHERE a."ConnectionId" = c."Id" AND a."Aggregator" = c."Aggregator";

                             DELETE FROM "AccessTokens" AS t
                             USING "BankAuthorisations" AS a, "BankConnections" AS c
                             WHERE a."Id" = t."AuthorisationId" AND c."Id" = a."ConnectionId"
                                 AND a."Aggregator" <> c."Aggregator";

                             UPDATE "AccessTokens" AS t
                             SET "AuthorisationId" = a."ConnectionId", "IntegrityTag" = NULL
                             FROM "BankAuthorisations" AS a
                             WHERE a."Id" = t."AuthorisationId";

                             UPDATE "BankAccounts" AS b
                             SET "ExternalId" = l."ExternalId"
                             FROM "BankAccountLinks" AS l, "BankConnections" AS c
                             WHERE l."AccountId" = b."Id" AND c."Id" = b."ConnectionId"
                                 AND l."Aggregator" = c."Aggregator";
                             """);

        migrationBuilder.RenameColumn(
            name: "AuthorisationId",
            table: "AccessTokens",
            newName: "ConnectionId");

        migrationBuilder.RenameIndex(
            name: "IX_AccessTokens_AuthorisationId",
            table: "AccessTokens",
            newName: "IX_AccessTokens_ConnectionId");

        migrationBuilder.DropColumn(
            name: "TransactionsSyncedThrough",
            table: "BankAccounts");

        migrationBuilder.DropTable(
            name: "BankAccountLinks");

        migrationBuilder.DropTable(
            name: "BankAuthorisations");

        migrationBuilder.CreateIndex(
            name: "IX_BankConnections_UserId_ExternalProviderIdBlindIndex",
            table: "BankConnections",
            columns: new[] { "UserId", "ExternalProviderIdBlindIndex" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BankAccounts_ConnectionId_ExternalId",
            table: "BankAccounts",
            columns: new[] { "ConnectionId", "ExternalId" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_AccessTokens_BankConnections_ConnectionId",
            table: "AccessTokens",
            column: "ConnectionId",
            principalTable: "BankConnections",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
