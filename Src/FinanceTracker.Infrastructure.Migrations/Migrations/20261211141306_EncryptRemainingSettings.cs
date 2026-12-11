using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// Settings that say how something behaves are encrypted like the values around them, e.g. a savings goal's direction
/// or a rule's conditions. Columns become text here, and startup encrypts the plain values in place before it re-tags
/// the rows. Row integrity tags cover encrypted values, so the tables' tags are cleared.
/// </summary>
public partial class _20261211141306_EncryptRemainingSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Thing",
            table: "SharingActivities",
            type: "text",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AlterColumn<string>(
            name: "Change",
            table: "SharingActivities",
            type: "text",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AlterColumn<string>(
            name: "Direction",
            table: "Settlements",
            type: "text",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AlterColumn<string>(
            name: "Automatic",
            table: "Settlements",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "Source",
            table: "SavingsGoals",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text",
            oldDefaultValue: "Manual");

        migrationBuilder.AlterColumn<string>(
            name: "Direction",
            table: "SavingsGoals",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text",
            oldDefaultValue: "MoneyIn");

        migrationBuilder.AlterColumn<string>(
            name: "StopProcessing",
            table: "Rules",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "IsEnabled",
            table: "Rules",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "IsOff",
            table: "PaySchedules",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "IsChosen",
            table: "PaySchedules",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "YearInReviewByTaxYear",
            table: "NotificationSettings",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "ShowAmountsOnLockScreen",
            table: "NotificationSettings",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "Kind",
            table: "Notifications",
            type: "text",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AlterColumn<string>(
            name: "IsStale",
            table: "NetWorthSnapshots",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "IsDerived",
            table: "NetWorthSnapshots",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "IsMortgage",
            table: "Debts",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "RollsGoalOn",
            table: "CalendarEvents",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "CountsTransfersOut",
            table: "Budgets",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "IsDismissed",
            table: "BillSuggestions",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "PriceHistoryRebuilt",
            table: "Bills",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "EndedByUser",
            table: "Bills",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "TagsSetByUser",
            table: "BankTransactions",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "NoteSetByUser",
            table: "BankTransactions",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "LabelledAsTransfer",
            table: "BankTransactions",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "HistoryBackfilled",
            table: "BankAccounts",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.AlterColumn<string>(
            name: "IsStale",
            table: "BalanceSnapshots",
            type: "text",
            nullable: false,
            oldClrType: typeof(bool),
            oldType: "boolean");

        migrationBuilder.Sql("""UPDATE "BalanceSnapshots" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "BankAccounts" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "BankTransactions" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "Bills" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "BillSuggestions" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "Budgets" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "CalendarEvents" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "Debts" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "NetWorthSnapshots" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "Notifications" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "NotificationSettings" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "PaySchedules" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "Rules" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "SavingsGoals" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "Settlements" SET "IntegrityTag" = NULL;""");
        migrationBuilder.Sql("""UPDATE "SharingActivities" SET "IntegrityTag" = NULL;""");
    }

    /// <summary>
    /// Can't be undone in SQL, as the values are encrypted by then. Restore a backup taken before it instead.
    /// </summary>
    /// <param name="migrationBuilder">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException(
            "Encrypted settings can't be turned back into plain columns. Restore a backup taken before this migration.");
}
