using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261211221530_QuartzSchema410 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                             DO $$
                             BEGIN
                               IF to_regclass('qrtz_execution_history') IS NOT NULL THEN
                                 ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS requested_by varchar(200) NULL;
                                 ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS items text NULL;
                                 ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS item_count integer NULL;
                                 ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS failed_item_count integer NULL;
                               END IF;
                             END $$;
                             """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Left as they are.
    }
}
