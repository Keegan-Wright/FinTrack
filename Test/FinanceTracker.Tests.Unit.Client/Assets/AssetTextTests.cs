using FinanceTracker.Client.Components.Assets;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Tests.Unit.Client.Assets;

public class AssetTextTests
{
    [Test]
    public async Task Reminder_SaysWhenItsNext_DueOrNone()
    {
        // Arrange
        using CultureScope culture = new();
        Asset reminded = AssetsPageTests.Asset("Home", 250_000m);
        Asset due = AssetsPageTests.Asset("Pension", 40_000m, isUpdateDue: true);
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

    [Test]
    public async Task ValueCaption_SaysWhenPaymentsSinceMovedIt()
    {
        // Arrange
        using CultureScope culture = new();
        Asset valued = AssetsPageTests.Asset("Pension", 40_000m, AssetKind.Pension);
        Asset paidInto = new()
        {
            Id = valued.Id, Name = valued.Name, Kind = valued.Kind, Value = 40_900m, ValuedOn = valued.ValuedOn,
            Values = valued.Values
        };

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(AssetText.ValueCaption(valued)).IsEqualTo("Valued 2 Aug 2026");
            await Assert.That(AssetText.ValueCaption(paidInto)).IsEqualTo("Valued 2 Aug 2026, with payments since");
        }
    }

    [Test]
    [Arguments(TransferDecidedBy.User, null, "Chosen by hand")]
    [Arguments(TransferDecidedBy.Rule, "Pension top up", "By rule Pension top up")]
    public async Task Reason_Payment_SaysHowItWasLinked(TransferDecidedBy decidedBy, string? rule, string expected)
    {
        AssetPaymentItem payment = new()
        {
            TransactionId = Guid.NewGuid(), Description = "PENSION CO", AccountName = "Current", Amount = 900m,
            PaidAt = DateTime.UtcNow, DecidedBy = decidedBy, RuleName = rule
        };

        await Assert.That(AssetText.Reason(payment)).IsEqualTo(expected);
    }

    [Test]
    public async Task EquityCaption_SaysWhatItsAfter()
    {
        // Arrange
        using CultureScope culture = new();
        Debt first = new() { Id = Guid.NewGuid(), Name = "Mortgage", Owed = 150_000m, Forecast = new DebtForecast() };

        Debt second = new()
            { Id = Guid.NewGuid(), Name = "Second charge", Owed = 50_000m, Forecast = new DebtForecast() };

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(AssetText.EquityCaption([first])).IsEqualTo("After £150,000.00 owed on Mortgage");

            await Assert.That(AssetText.EquityCaption([first, second]))
                .IsEqualTo("After £200,000.00 owed on 2 mortgages");
        }
    }

    [Test]
    public async Task Summary_AnIsa_SaysSo()
    {
        // Arrange
        using CultureScope culture = new();
        Asset isa = new()
        {
            Id = Guid.NewGuid(), Name = "Cash ISA", Kind = AssetKind.Cash, Value = 5_000m,
            ValuedOn = new DateOnly(2026, 10, 3), IsIsa = true
        };

        // Act, Assert
        await Assert.That(AssetText.Summary(isa)).IsEqualTo("Cash ISA · valued 3 Oct 2026");
    }
}
