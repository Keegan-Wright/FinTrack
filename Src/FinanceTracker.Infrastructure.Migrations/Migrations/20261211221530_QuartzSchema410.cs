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
                               IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                                              WHERE table_name = 'qrtz_execution_history' AND column_name = 'requested_by') THEN
                                 ALTER TABLE qrtz_execution_history ADD COLUMN requested_by varchar(200) null;
                               END IF;
                             END $$;

                             DO $$
                             BEGIN
                               IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                                              WHERE table_name = 'qrtz_execution_history' AND column_name = 'items') THEN
                                 ALTER TABLE qrtz_execution_history ADD COLUMN items text null;
                               END IF;
                             END $$;

                             DO $$
                             BEGIN
                               IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                                              WHERE table_name = 'qrtz_execution_history' AND column_name = 'item_count') THEN
                                 ALTER TABLE qrtz_execution_history ADD COLUMN item_count integer null;
                               END IF;
                             END $$;

                             DO $$
                             BEGIN
                               IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                                              WHERE table_name = 'qrtz_execution_history' AND column_name = 'failed_item_count') THEN
                                 ALTER TABLE qrtz_execution_history ADD COLUMN failed_item_count integer null;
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
