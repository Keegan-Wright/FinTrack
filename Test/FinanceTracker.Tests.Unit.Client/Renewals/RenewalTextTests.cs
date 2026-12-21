using FinanceTracker.Client.Components.Renewals;
using FinanceTracker.Contracts.Renewals;

namespace FinanceTracker.Tests.Unit.Client.Renewals;

public class RenewalTextTests
{
    private static readonly DateOnly Today = new(2026, 11, 2);

    [Test]
    [Arguments(2026, 11, 2, "today")]
    [Arguments(2026, 11, 3, "tomorrow")]
    [Arguments(2026, 12, 2, "in 30 days")]
    [Arguments(2027, 5, 2, "in 6 months")]
    [Arguments(2036, 11, 2, "in 10 years")]
    public async Task DueIn_SaysHowSoonInTheLargestUnitThatReads(int year, int month, int day, string expected) =>
        await Assert.That(RenewalText.DueIn(new DateOnly(year, month, day), Today)).IsEqualTo(expected);

    [Test]
    public async Task Due_Passed_SaysItWasDue()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string due = RenewalText.Due(Renewal(new DateOnly(2026, 10, 30)), Today);

        // Assert
        await Assert.That(due).IsEqualTo("Was due 30 Oct 2026");
    }

    [Test]
    public async Task DueClause_FollowsAName()
    {
        // Arrange
        using CultureScope culture = new();

        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(RenewalText.DueClause(Renewal(new DateOnly(2027, 3, 14)), Today))
                .IsEqualTo("due 14 Mar 2027");

            await Assert.That(RenewalText.DueClause(Renewal(new DateOnly(2026, 10, 30)), Today))
                .IsEqualTo("was due 30 Oct 2026");
        }
    }

    [Test]
    [Arguments(12, 30, "Every year · reminded 30 days before")]
    [Arguments(120, 90, "Every 10 years · reminded 90 days before")]
    [Arguments(6, 1, "Every 6 months · reminded the day before")]
    [Arguments(1, 0, "Every month · reminded on the day")]
    public async Task Schedule_SaysHowOftenAndWhen(int months, int days, string expected)
    {
        // Arrange
        Renewal renewal = Renewal(Today);

        renewal = new Renewal
        {
            Name = renewal.Name, RenewsOn = renewal.RenewsOn, RenewEveryMonths = months, RemindDaysBefore = days
        };

        // Act and assert
        await Assert.That(RenewalText.Schedule(renewal)).IsEqualTo(expected);
    }

    [Test]
    public async Task Summary_NamesWhoItsWith()
    {
        // Arrange
        Renewal renewal = new()
        {
            Name = "MOT", Kind = RenewalKind.Mot, Provider = "Example Garage", RenewsOn = Today
        };

        // Act and assert
        await Assert.That(RenewalText.Summary(renewal)).IsEqualTo("MOT · Example Garage");
    }

    private static Renewal Renewal(DateOnly renewsOn) => new()
    {
        Name = "Car insurance", RenewsOn = renewsOn, RenewEveryMonths = 12, RemindDaysBefore = 30
    };
}
