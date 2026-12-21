using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Tests.Unit.Domain.Assets;

[Category("Domain")]
public class AssetTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateOnly Added = new(2026, 8, 2);

    [Test]
    [Arguments("", 1000, 3)]
    [Arguments("Home", -1, 3)]
    [Arguments("Home", 1000, 0)]
    [Arguments("Home", 1000, 25)]
    public async Task Constructor_InvalidNameValueOrReminder_Throws(string name, double value, int remindEveryMonths) =>
        await Assert.That(() => new Asset(UserId, name, AssetKind.Property, (decimal)value, Added, remindEveryMonths))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_UndefinedKind_Throws() =>
        await Assert.That(() => new Asset(UserId, "Home", (AssetKind)99, 1000m, Added, null))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task Constructor_TrimsTheNameAndStartsItsHistory()
    {
        // Act
        Asset asset = new(UserId, "  Home  ", AssetKind.Property, 250_000m, Added, 3);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(asset.Name).IsEqualTo("Home");
            await Assert.That(asset.Values).IsEquivalentTo([new AssetValue(Added, 250_000m)]);
            await Assert.That(asset.ValuedFrom).IsEqualTo(Added);
            await Assert.That(asset.Latest.Value).IsEqualTo(250_000m);
        }
    }

    [Test]
    public async Task SetValue_KeepsTheHistoryInDayOrder_AndReplacesTheSameDay()
    {
        // Arrange
        Asset asset = Home();

        // Act
        asset.SetValue(new DateOnly(2026, 11, 2), 262_000m);
        asset.SetValue(new DateOnly(2026, 9, 1), 255_000m);
        asset.SetValue(new DateOnly(2026, 11, 2), 260_000m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(asset.Values.Select(static x => x.On)).IsEquivalentTo(
                [Added, new DateOnly(2026, 9, 1), new DateOnly(2026, 11, 2)],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(asset.Latest).IsEqualTo(new AssetValue(new DateOnly(2026, 11, 2), 260_000m));
        }
    }

    [Test]
    public async Task SetValue_BeforeItsFirst_MovesWhenItCountsFrom()
    {
        // Arrange
        Asset asset = Home();

        // Act
        asset.SetValue(new DateOnly(2026, 1, 1), 240_000m);

        // Assert
        await Assert.That(asset.ValuedFrom).IsEqualTo(new DateOnly(2026, 1, 1));
    }

    [Test]
    public async Task SetValue_Negative_Throws() =>
        await Assert.That(() => Home().SetValue(Added, -1m)).Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task ValueOn_IsTheLatestByThen_AndNothingBeforeItsFirst()
    {
        // Arrange
        Asset asset = Home();
        asset.SetValue(new DateOnly(2026, 10, 1), 260_000m);

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(asset.ValueOn(new DateOnly(2026, 8, 1))).IsNull();
            await Assert.That(asset.ValueOn(Added)).IsEqualTo(250_000m);
            await Assert.That(asset.ValueOn(new DateOnly(2026, 9, 30))).IsEqualTo(250_000m);
            await Assert.That(asset.ValueOn(new DateOnly(2026, 12, 25))).IsEqualTo(260_000m);
        }
    }

    [Test]
    public async Task ValueOn_WithMovements_CountsThoseAfterTheLatestValueUntilTheNext()
    {
        // Arrange
        Asset asset = Home();
        asset.SetValue(new DateOnly(2026, 10, 1), 260_000m);

        AssetMovement[] movements =
        [
            new(new DateOnly(2026, 7, 1), 5_000m),
            new(Added, 1_000m),
            new(new DateOnly(2026, 9, 1), 900m),
            new(new DateOnly(2026, 9, 15), -400m),
            new(new DateOnly(2026, 11, 1), 2_000m)
        ];

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(asset.ValueOn(new DateOnly(2026, 7, 1), movements)).IsNull();
            await Assert.That(asset.ValueOn(Added, movements)).IsEqualTo(250_000m);
            await Assert.That(asset.ValueOn(new DateOnly(2026, 9, 1), movements)).IsEqualTo(250_900m);
            await Assert.That(asset.ValueOn(new DateOnly(2026, 9, 30), movements)).IsEqualTo(250_500m);
            await Assert.That(asset.ValueOn(new DateOnly(2026, 10, 1), movements)).IsEqualTo(260_000m);
            await Assert.That(asset.ValueOn(new DateOnly(2026, 11, 2), movements)).IsEqualTo(262_000m);
        }
    }

    [Test]
    public async Task RemoveValue_TakesItOut_AndSaysWhenThereWasNone()
    {
        // Arrange
        Asset asset = Home();
        asset.SetValue(new DateOnly(2026, 10, 1), 260_000m);

        // Act
        bool removed = asset.RemoveValue(new DateOnly(2026, 10, 1));
        bool removedAgain = asset.RemoveValue(new DateOnly(2026, 10, 1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(removedAgain).IsFalse();
            await Assert.That(asset.Latest.Value).IsEqualTo(250_000m);
        }
    }

    [Test]
    public async Task RemoveValue_ItsOnlyOne_Throws() =>
        await Assert.That(() => Home().RemoveValue(Added)).Throws<DomainRuleException>();

    [Test]
    public async Task IsUpdateDue_TheMonthsAfterItsLatestValue()
    {
        // Arrange
        Asset asset = Home();

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(asset.UpdateDueOn).IsEqualTo(new DateOnly(2026, 11, 2));
            await Assert.That(asset.IsUpdateDue(new DateOnly(2026, 11, 1))).IsFalse();
            await Assert.That(asset.IsUpdateDue(new DateOnly(2026, 11, 2))).IsTrue();
        }
    }

    [Test]
    public async Task IsUpdateDue_NoReminder_Never()
    {
        // Arrange
        Asset asset = Home();

        // Act
        asset.ChangeReminder(null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(asset.UpdateDueOn).IsNull();
            await Assert.That(asset.IsUpdateDue(new DateOnly(2030, 1, 1))).IsFalse();
        }
    }

    [Test]
    public async Task ChooseIsa_Investments_IsAnIsa()
    {
        // Arrange
        Asset shares = Shares();

        // Act
        shares.ChooseIsa(true);

        // Assert
        await Assert.That(shares.IsIsa).IsTrue();
    }

    [Test]
    public async Task ChooseIsa_AHome_Throws() =>
        await Assert.That(() => Home().ChooseIsa(true)).Throws<DomainRuleException>();

    [Test]
    public async Task ChangeKind_ToAPension_StopsItBeingAnIsa()
    {
        // Arrange
        Asset shares = Shares();
        shares.ChooseIsa(true);

        // Act
        shares.ChangeKind(AssetKind.Pension);

        // Assert
        await Assert.That(shares.IsaChosen).IsNull();
    }

    [Test]
    public async Task SetIsaPaidElsewhere_KeepsOnePerTaxYear_AndZeroTakesItAway()
    {
        // Arrange
        Asset shares = Shares();
        shares.ChooseIsa(true);

        // Act
        shares.SetIsaPaidElsewhere(2025, 1_000m);
        shares.SetIsaPaidElsewhere(2026, 500m);
        shares.SetIsaPaidElsewhere(2026, 750m);
        shares.SetIsaPaidElsewhere(2025, 0m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(shares.IsaPaidElsewhereIn(2026)).IsEqualTo(750m);
            await Assert.That(shares.IsaPaidElsewhereIn(2025)).IsEqualTo(0m);
            await Assert.That(shares.IsaPaidElsewhere.Count).IsEqualTo(1);
        }
    }

    [Test]
    public async Task SetIsaPaidElsewhere_NotAnIsa_Throws() =>
        await Assert.That(() => Shares().SetIsaPaidElsewhere(2026, 100m)).Throws<DomainRuleException>();

    [Test]
    public async Task SetIsaPaidElsewhere_BelowZero_Throws()
    {
        // Arrange
        Asset shares = Shares();
        shares.ChooseIsa(true);

        // Act, Assert
        await Assert.That(() => shares.SetIsaPaidElsewhere(2026, -1m)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments(0)]
    [Arguments(null)]
    public async Task ChangeAddedEachMonth_NothingAdded_KeepsNone(int? amount)
    {
        // Arrange
        Asset pension = new(UserId, "Workplace pension", AssetKind.Pension, 20_000m, Added, null);
        pension.ChangeAddedEachMonth(300m);

        // Act
        pension.ChangeAddedEachMonth(amount);

        // Assert
        await Assert.That(pension.AddedEachMonth).IsNull();
    }

    [Test]
    public async Task ChangeAddedEachMonth_BelowZero_Throws()
    {
        // Arrange
        Asset pension = new(UserId, "Workplace pension", AssetKind.Pension, 20_000m, Added, null);

        // Act & Assert
        await Assert.That(() => pension.ChangeAddedEachMonth(-1m)).Throws<ArgumentOutOfRangeException>();
    }

    private static Asset Shares() => new(UserId, "Stocks ISA", AssetKind.Investments, 10_000m, Added, null);

    private static Asset Home() => new(UserId, "Home", AssetKind.Property, 250_000m, Added, 3);
}
