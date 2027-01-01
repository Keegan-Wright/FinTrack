using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Tests.Unit.Domain.PayPeriods;

[Category("Domain")]
public class PayScheduleTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly DateOnly Today = On(11, 4);

    [Test]
    public async Task Update_SamePay_AddsItsNewPayDays()
    {
        // Arrange
        PaySchedule schedule = new(UserId, Pay("ACME LTD", 2400m, On(7, 31), On(8, 28),
            On(9, 30)));

        // Act
        schedule.Update([Pay("ACME LTD", 2450m, On(8, 28), On(9, 30), On(10, 30))], [], Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(schedule.PayDays).Count().IsEqualTo(4);
            await Assert.That(schedule.Amount).IsEqualTo(2450m);
        }
    }

    [Test]
    public async Task Update_PayNoLongerFound_MovesToTheLargestFound()
    {
        // Arrange
        PaySchedule schedule = new(UserId, Pay("OLD JOB", 2000m, On(6, 30)));

        // Act
        schedule.Update([Pay("NEW JOB", 2400m, On(10, 30)), Pay("SIDE GIG", 300m, On(10, 15))], [], Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(schedule.Name).IsEqualTo("NEW JOB");
            await Assert.That(schedule.PayDays).IsEquivalentTo([new DateOnly(2026, 10, 30)]);
        }
    }

    [Test]
    public async Task Update_ChosenPayNotFound_IsKept()
    {
        // Arrange
        PaySchedule schedule = new(UserId, Pay("ACME LTD", 2400m, On(10, 30)));
        schedule.Choose(Pay("SIDE GIG", 300m, On(10, 15)));

        // Act
        schedule.Update([Pay("ACME LTD", 2400m, On(10, 30))], [], Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(schedule.Name).IsEqualTo("SIDE GIG");
            await Assert.That(schedule.IsChosen).IsTrue();
        }
    }

    [Test]
    public async Task Calendar_TurnedOff_IsCalendarMonthsUntilTurnedOn()
    {
        // Arrange
        PaySchedule schedule = new(UserId, Pay("ACME LTD", 2400m, On(10, 30)));

        // Act
        schedule.TurnOff();
        bool offFollowsPay = schedule.Calendar(Today).FollowsPay;
        schedule.TurnOn();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(offFollowsPay).IsFalse();
            await Assert.That(schedule.Calendar(Today).FollowsPay).IsTrue();
        }
    }

    [Test]
    public async Task Update_PaidWeeksEarly_TakesItUpOnceItsDue()
    {
        // Arrange, due on 31 Dec and paid on the 10th
        PaySchedule schedule = UpToNovember();
        ReceivedPay early = new(On(12, 10), 2500m);
        PayPeriod january = new(On(12, 31), new DateOnly(2027, 1, 28), 2027, 1);

        // Act
        schedule.Update([], [early], On(12, 30));
        int beforeItsDue = schedule.PayDays.Count;
        schedule.Update([], [early], On(12, 31));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(beforeItsDue).IsEqualTo(3);
            await Assert.That(schedule.PayDays).Contains(On(12, 10));
            await Assert.That(schedule.Amount).IsEqualTo(2500m);
            await Assert.That(schedule.Calendar(On(12, 31)).Containing(On(12, 31))).IsEqualTo(january);
            await Assert.That(schedule.ArrivedFor(january, On(12, 31))).IsEqualTo(On(12, 10));
        }
    }

    [Test]
    public async Task Update_OlderPaysFoundAfterAnEarlyOne_KeepsItsAmount()
    {
        // Arrange
        PaySchedule schedule = UpToNovember();
        ReceivedPay[] received = [new(On(11, 30), 2400m), new(On(12, 10), 2500m)];
        DetectedPay upToNovember = Pay("ACME LTD", 2400m, On(9, 30), On(10, 30), On(11, 30));

        // Act
        schedule.Update([upToNovember], received, On(12, 31));
        schedule.Update([upToNovember], received, On(12, 31));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(schedule.PayDays).Count().IsEqualTo(4);
            await Assert.That(schedule.Amount).IsEqualTo(2500m);
        }
    }

    [Test]
    public async Task Update_AfterAnEarlyPay_GoesOnWithTheSamePayer()
    {
        // Arrange, too few in a row to be found, while something smaller is
        PaySchedule schedule = UpToNovember();
        DateOnly january = new(2027, 1, 29);

        // Act
        schedule.Update([Pay("SIDE GIG", 300m, january)],
            [new ReceivedPay(On(12, 10), 2400m), new ReceivedPay(january, 2400m)], january);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(schedule.Name).IsEqualTo("ACME LTD");
            await Assert.That(schedule.PayDays).Contains(january);
            await Assert.That(schedule.Calendar(january).Containing(january).Start).IsEqualTo(january);
        }
    }

    [Test]
    public async Task Update_OnlyExpensesSinceTheLastPay_IsStillWaiting()
    {
        // Arrange
        PaySchedule schedule = UpToNovember();
        DateOnly today = new(2027, 1, 1);

        // Act
        schedule.Update([], [new ReceivedPay(On(12, 10), 150m)], today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(schedule.PayDays).Count().IsEqualTo(3);
            await Assert.That(schedule.Calendar(today).Containing(today).Start).IsEqualTo(On(11, 30));
        }
    }

    private static PaySchedule UpToNovember() =>
        new(UserId, Pay("ACME LTD", 2400m, On(9, 30), On(10, 30), On(11, 30)));

    private static DateOnly On(int month, int day) => new(2026, month, day);

    private static DetectedPay Pay(string name, decimal amount, params DateOnly[] payDays) =>
        new(AccountId, name.Replace(" ", string.Empty, StringComparison.Ordinal), name, amount,
            PayPattern.LastWorkingDay, payDays);
}
