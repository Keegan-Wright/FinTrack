using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Infrastructure.Migrations.Migrations;

/// <summary>
/// Brings Quartz's tables up to Quartz.NET 4.9, which refuses to start without them. Its <c>ProvisionSchema</c> makes
/// the tables on a new database but never changes ones that exist, so a database it set up under 4.8 needs these.
/// The same as Quartz.NET 4.9.1's <c>database/migrations/4.9</c> Postgres scripts. They add the fired trigger
/// occurrence, the execution history's due time, delay, origin and exception type, and the trigger status table. Each
/// step is skipped when it's been done, and the whole is skipped on a database Quartz hasn't set up yet, which gets the
/// 4.9 tables when it starts.
/// </summary>
public partial class _20261203111813_QuartzSchema49 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
              IF to_regclass('qrtz_fired_triggers') IS NOT NULL THEN
                ALTER TABLE qrtz_fired_triggers ADD COLUMN IF NOT EXISTS occurrence_time bigint NULL;
                ALTER TABLE qrtz_fired_triggers ADD COLUMN IF NOT EXISTS retry_attempt integer NULL;
              END IF;

              IF to_regclass('qrtz_execution_history') IS NOT NULL THEN
                ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS due_time bigint NULL;
                ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS start_delay bigint NULL;
                ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS origin integer NULL;
                ALTER TABLE qrtz_execution_history ADD COLUMN IF NOT EXISTS exception_type text NULL;

                CREATE TABLE IF NOT EXISTS qrtz_trigger_status (
                  sched_name text NOT NULL,
                  trigger_group text NOT NULL,
                  trigger_name text NOT NULL,
                  first_fired_time bigint NOT NULL,
                  last_fired_time bigint NOT NULL,
                  last_result integer NOT NULL,
                  last_run_time bigint NOT NULL,
                  last_instance_name text NOT NULL,
                  last_entry_id text NULL,
                  last_summary text NULL,
                  last_success_time bigint NULL,
                  last_failure_time bigint NULL,
                  last_failure_message text NULL,
                  consecutive_failures integer NOT NULL DEFAULT 0,
                  run_count bigint NOT NULL DEFAULT 0,
                  failure_count bigint NOT NULL DEFAULT 0,
                  PRIMARY KEY (sched_name, trigger_group, trigger_name)
                );
              END IF;
            END $$;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Left as they are. Quartz 4.8 never names the new columns or the table, so it runs with them there
    }
}
