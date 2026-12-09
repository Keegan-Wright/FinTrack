using FinanceTracker.Client.Components.Assets;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Tests.Unit.Client.NetWorth;

namespace FinanceTracker.Tests.Unit.Client.Assets;

public class AssetTextTests
{
    [Test]
    public async Task Reminder_SaysWhenItsNext_DueOrNone()
    {
        // Arrange
        using CultureScope culture = new();
        Asset reminded = NetWorthPageTests.Asset("Home", 250_000m);
        Asset due = NetWorthPageTests.Asset("Pension", 40_000m, isUpdateDue: true);
        Asset monthly = new()
        {
            Name = "Shares", RemindEveryMonths = 1, UpdateDueOn = new DateOnly(2026, 12, 2),
            ValuedOn = new DateOnly(2026, 11, 2)
        };
        Asset never = new() { Name = "Car", RemindEveryMonths = null };

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(AssetText.Reminder(reminded)).IsEqualTo("Reminded every 3 months, next on 2 Nov 2026");
            await Assert.That(AssetText.Reminder(due)).IsEqualTo("Due a new value");
            await Assert.That(AssetText.Reminder(monthly)).IsEqualTo("Reminded every month, next on 2 Dec 2026");
            await Assert.That(AssetText.Reminder(never)).IsEqualTo("No reminder to update it");
        }
    }

    [Test]
    public async Task ChangeFromBefore_SaysTheChangeSinceTheValueBefore_NothingForTheFirst()
    {
        // Arrange
        using CultureScope culture = new();
        List<AssetValue> values =
        [
            new() { On = new DateOnly(2026, 8, 2), Value = 250_000m },
            new() { On = new DateOnly(2026, 11, 2), Value = 262_500m },
            new() { On = new DateOnly(2026, 12, 1), Value = 260_000m }
        ];

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(AssetText.ChangeFromBefore(values, 0)).IsNull();
            await Assert.That(AssetText.ChangeFromBefore(values, 1)).IsEqualTo("+£12,500.00 since 2 Aug 2026");
            await Assert.That(AssetText.ChangeFromBefore(values, 2)).IsEqualTo("-£2,500.00 since 2 Nov 2026");
        }
    }
}
