using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Renewals;

namespace FinanceTracker.Tests.Unit.Domain.Renewals;

[Category("Domain")]
public class RenewalTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateOnly Due = new(2027, 3, 14);

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Constructor_NoName_Throws(string name) =>
        await Assert.That(() => new Renewal(UserId, name, RenewalKind.Insurance, Due))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_UndefinedKind_Throws() =>
        await Assert.That(() => new Renewal(UserId, "Car insurance", (RenewalKind)99, Due))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task Constructor_TrimsTheName_AndRunsAYearWithAMonthsReminder()
    {
        // Act
        Renewal renewal = new(UserId, "  Car insurance  ", RenewalKind.Insurance, Due);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renewal.Name).IsEqualTo("Car insurance");
            await Assert.That(renewal.RenewEveryMonths).IsEqualTo(Renewal.DefaultRenewEveryMonths);
            await Assert.That(renewal.RemindDaysBefore).IsEqualTo(Renewal.DefaultRemindDaysBefore);
            await Assert.That(renewal.RemindFrom).IsEqualTo(new DateOnly(2027, 2, 12));
            await Assert.That(renewal.History).IsEmpty();
        }
    }

    [Test]
    public async Task Describe_TrimsEach_AndBlankIsNone()
    {
        // Arrange
        Renewal renewal = CarInsurance();

        // Act
        renewal.Describe("  Example Insurer  ", "   ", " Covers both drivers ");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renewal.Provider).IsEqualTo("Example Insurer");
            await Assert.That(renewal.Reference).IsNull();
            await Assert.That(renewal.Notes).IsEqualTo("Covers both drivers");
        }
    }

    [Test]
    [Arguments(0, 30)]
    [Arguments(121, 30)]
    [Arguments(12, -1)]
    [Arguments(12, 366)]
    public async Task Schedule_OutOfRange_Throws(int renewEveryMonths, int remindDaysBefore) =>
        await Assert.That(() => CarInsurance().Schedule(Due, renewEveryMonths, remindDaysBefore))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task Renew_MovesTheDateOnByItsMonths_AndKeepsTheOldDate()
    {
        // Arrange
        Renewal renewal = CarInsurance();
        renewal.Schedule(Due, 120, 90);

        // Act
        renewal.Renew(new DateOnly(2027, 3, 1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renewal.RenewsOn).IsEqualTo(new DateOnly(2037, 3, 14));
            await Assert.That(renewal.History).IsEquivalentTo([new PastRenewal(Due, new DateOnly(2027, 3, 1))]);
        }
    }

    [Test]
    [Arguments(2027, 2, 11, false)]
    [Arguments(2027, 2, 12, true)]
    [Arguments(2027, 4, 1, true)]
    public async Task IsReminderDue_FromItsDaysBefore(int year, int month, int day, bool expected) =>
        await Assert.That(CarInsurance().IsReminderDue(new DateOnly(year, month, day))).IsEqualTo(expected);

    [Test]
    public async Task UnlinkBillAndAsset_OnlyTheOnesItLinksTo()
    {
        // Arrange
        Bill bill = new(UserId, Guid.NewGuid(), "Car insurance", "EXAMPLE INSURER", BillFrequency.Monthly, 45m, Due,
            BillSource.Manual);

        Asset car = new(UserId, "Car", AssetKind.Vehicle, 8_000m, Due, null);
        Renewal renewal = CarInsurance();
        renewal.PaidBy(bill);
        renewal.For(car);

        // Act
        bool otherBill = renewal.UnlinkBill(Guid.NewGuid());
        bool otherAsset = renewal.UnlinkAsset(Guid.NewGuid());
        bool itsBill = renewal.UnlinkBill(bill.Id);
        bool itsAsset = renewal.UnlinkAsset(car.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(otherBill).IsFalse();
            await Assert.That(otherAsset).IsFalse();
            await Assert.That(itsBill).IsTrue();
            await Assert.That(itsAsset).IsTrue();
            await Assert.That(renewal.BillId).IsNull();
            await Assert.That(renewal.AssetId).IsNull();
        }
    }

    private static Renewal CarInsurance() => new(UserId, "Car insurance", RenewalKind.Insurance, Due);
}
