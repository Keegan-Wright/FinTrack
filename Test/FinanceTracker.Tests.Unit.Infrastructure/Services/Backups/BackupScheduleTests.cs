using FinanceTracker.Contracts.Backups;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Automation;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupScheduleTests : UnitTestBase
{
    [Test]
    public async Task ToExpression_Daily_RunsEveryDayAtTheTime()
    {
        // Act
        string expression = BackupSchedule.ToExpression(BackupFrequency.Daily, DayOfWeek.Monday, new TimeOnly(3, 15));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(expression).IsEqualTo("0 15 3 * * ?");
            await Assert.That(JobSchedules.IsReadable(expression)).IsTrue();
        }
    }

    [Test]
    public async Task ToExpression_Weekly_RunsOnTheDayAtTheTime()
    {
        // Act
        string expression = BackupSchedule.ToExpression(BackupFrequency.Weekly, DayOfWeek.Sunday, new TimeOnly(23, 5));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(expression).IsEqualTo("0 5 23 ? * SUN");
            await Assert.That(JobSchedules.IsReadable(expression)).IsTrue();
        }
    }

    [Test]
    public async Task ToExpression_Custom_Throws()
    {
        // Act & Assert
        await Assert.That(() => BackupSchedule.ToExpression(BackupFrequency.Custom, DayOfWeek.Monday, TimeOnly.MinValue))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments(BackupFrequency.Daily, DayOfWeek.Sunday, 3, 0)]
    [Arguments(BackupFrequency.Weekly, DayOfWeek.Wednesday, 18, 45)]
    [Arguments(BackupFrequency.Weekly, DayOfWeek.Saturday, 0, 0)]
    public async Task Read_WhatToExpressionWrote_GivesItBack(BackupFrequency frequency, DayOfWeek day, int hour,
        int minute)
    {
        // Arrange
        string expression = BackupSchedule.ToExpression(frequency, day, new TimeOnly(hour, minute));

        // Act
        BackupFrequency read = BackupSchedule.Read(expression, out DayOfWeek readDay, out TimeOnly readTime);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read).IsEqualTo(frequency);
            await Assert.That(readTime).IsEqualTo(new TimeOnly(hour, minute));
            if (frequency == BackupFrequency.Weekly)
            {
                await Assert.That(readDay).IsEqualTo(day);
            }
        }
    }

    [Test]
    public async Task Read_TheJobsFirstSchedule_IsDailyAtThree()
    {
        // Act, as BackupScheduledJobs starts it
        BackupFrequency read = BackupSchedule.Read("0 0 3 * * ?", out _, out TimeOnly time);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read).IsEqualTo(BackupFrequency.Daily);
            await Assert.That(time).IsEqualTo(new TimeOnly(3, 0));
        }
    }

    [Test]
    [Arguments("0 0 */6 * * ?")]
    [Arguments("0 0 3 1 * ?")]
    [Arguments("0 0 3 ? * MON-FRI")]
    [Arguments("0 0 25 * * ?")]
    [Arguments("0 61 3 * * ?")]
    public async Task Read_AnythingElse_IsCustom(string expression)
    {
        // Act & Assert
        await Assert.That(BackupSchedule.Read(expression, out _, out _)).IsEqualTo(BackupFrequency.Custom);
    }
}
