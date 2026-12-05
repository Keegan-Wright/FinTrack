using FinanceTracker.Domain.Forecasting;

namespace FinanceTracker.Tests.Unit.Domain.Forecasting;

[Category("Domain")]
public class ForecastSettingsTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 9, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task New_KeepsNothingAndIsNotBelow()
    {
        // Act
        ForecastSettings settings = new(Guid.NewGuid());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.KeepAtLeast).IsEqualTo(0m);
            await Assert.That(settings.BelowZeroSince).IsNull();
        }
    }

    [Test]
    public async Task ChangeKeepAtLeast_ChangesIt()
    {
        // Arrange
        ForecastSettings settings = new(Guid.NewGuid());

        // Act
        settings.ChangeKeepAtLeast(150m);

        // Assert
        await Assert.That(settings.KeepAtLeast).IsEqualTo(150m);
    }

    [Test]
    public async Task ChangeKeepAtLeast_BelowNothing_Throws()
    {
        // Arrange
        ForecastSettings settings = new(Guid.NewGuid());

        // Act and assert
        await Assert.That(() => settings.ChangeKeepAtLeast(-1m)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task RecordForecast_GoesBelow_IsSaidOnce()
    {
        // Arrange
        ForecastSettings settings = new(Guid.NewGuid());

        // Act
        bool first = settings.RecordForecast(goesBelowZero: true, Now);
        bool second = settings.RecordForecast(goesBelowZero: true, Now.AddHours(1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(first).IsTrue();
            await Assert.That(second).IsFalse();
            await Assert.That(settings.BelowZeroSince).IsEqualTo(Now);
        }
    }

    [Test]
    public async Task RecordForecast_BackAboveThenBelowAgain_IsSaidAgain()
    {
        // Arrange
        ForecastSettings settings = new(Guid.NewGuid());
        settings.RecordForecast(goesBelowZero: true, Now);

        // Act
        bool above = settings.RecordForecast(goesBelowZero: false, Now.AddHours(1));
        bool belowAgain = settings.RecordForecast(goesBelowZero: true, Now.AddHours(2));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(above).IsFalse();
            await Assert.That(belowAgain).IsTrue();
            await Assert.That(settings.BelowZeroSince).IsEqualTo(Now.AddHours(2));
        }
    }

    [Test]
    public async Task RecordForecast_NeverBelow_IsNotSaid()
    {
        // Arrange
        ForecastSettings settings = new(Guid.NewGuid());

        // Act
        bool said = settings.RecordForecast(goesBelowZero: false, Now);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(said).IsFalse();
            await Assert.That(settings.BelowZeroSince).IsNull();
        }
    }
}
