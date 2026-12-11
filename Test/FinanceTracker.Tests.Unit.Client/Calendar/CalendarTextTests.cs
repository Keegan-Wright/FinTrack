using FinanceTracker.Client.Components.Calendar;
using FinanceTracker.Contracts.Calendar;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Calendar;

public class CalendarTextTests
{
    [Test]
    public async Task Saving_InAGoal_SaysWhatsSavedOfTheTarget()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string? saving = CalendarText.Saving(Event(target: 100m, goalName: "Gifts", saved: 40m));
        string? noTarget = CalendarText.Saving(Event(goalName: "Gifts", saved: 40m));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(saving).IsEqualTo("£40.00 of £100.00 saved in Gifts");
            await Assert.That(noTarget).IsEqualTo("£40.00 saved in Gifts");
        }
    }

    [Test]
    public async Task Saving_WithoutAGoal_SaysWhatToSaveOrNothing()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string? toSave = CalendarText.Saving(Event(target: 100m));
        string? nothing = CalendarText.Saving(Event());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(toSave).IsEqualTo("Save £100.00 for it");
            await Assert.That(nothing).IsNull();
        }
    }

    [Test]
    [Arguments(CalendarDebtDate.PaidOff, null, "Forecast to be paid off")]
    [Arguments(CalendarDebtDate.Goal, true, "Your goal to pay it off, on track")]
    [Arguments(CalendarDebtDate.Goal, false, "Your goal to pay it off, behind")]
    [Arguments(CalendarDebtDate.DealEnds, null, "Mortgage deal ends")]
    public async Task DebtDate_SaysWhichDateItIs(CalendarDebtDate kind, bool? onTrack, string expected)
    {
        // Act
        string text = CalendarText.DebtDate(new CalendarDebtItem { Name = "Car loan", Kind = kind, OnTrack = onTrack });

        // Assert
        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    public async Task DebtIcon_ADealEnding_IsAHouse()
    {
        // Act
        string icon =
            CalendarText.DebtIcon(new CalendarDebtItem { Name = "Mortgage", Kind = CalendarDebtDate.DealEnds });

        // Assert
        await Assert.That(icon).IsEqualTo(Icons.Material.Outlined.House);
    }

    [Test]
    [Arguments(CalendarDebtDate.DealEnds, null, Color.Info)]
    [Arguments(CalendarDebtDate.Goal, false, Color.Warning)]
    [Arguments(CalendarDebtDate.PaidOff, null, Color.Success)]
    public async Task DebtColor_SaysWhatToMakeOfIt(CalendarDebtDate kind, bool? onTrack, Color expected) =>
        await Assert.That(CalendarText.DebtColor(new CalendarDebtItem
            {
                Name = "Debt", Kind = kind, OnTrack = onTrack
            }))
            .IsEqualTo(expected);

    [Test]
    [Arguments(CalendarPurchaseDate.ReturnBy, "Last day to return it, bought 2 May 2026")]
    [Arguments(CalendarPurchaseDate.WarrantyEnds, "Warranty ends, bought 2 May 2026")]
    public async Task PurchaseDate_SaysWhichDateItIsAndWhenItWasBought(CalendarPurchaseDate kind, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string text = CalendarText.PurchaseDate(Purchase(kind));

        // Assert
        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    [Arguments(CalendarPurchaseDate.ReturnBy, Icons.Material.Outlined.AssignmentReturn)]
    [Arguments(CalendarPurchaseDate.WarrantyEnds, Icons.Material.Outlined.VerifiedUser)]
    public async Task PurchaseIcon_IsTheDatesOwn(CalendarPurchaseDate kind, string expected) =>
        await Assert.That(CalendarText.PurchaseIcon(kind)).IsEqualTo(expected);

    [Test]
    public async Task PurchaseLink_OpensTheTransactionsOnTheDayItWasBought_SearchingForIt()
    {
        // Act
        string link = CalendarText.PurchaseLink(Purchase(CalendarPurchaseDate.ReturnBy));

        // Assert
        await Assert.That(link).IsEqualTo("Transactions#from=2026-05-02&to=2026-05-02&text=ELECTRICALS");
    }

    private static CalendarPurchaseItem Purchase(CalendarPurchaseDate kind) => new()
    {
        TransactionId = Guid.NewGuid(),
        Description = "ELECTRICALS",
        Paid = 49.99m,
        BoughtOn = new DateOnly(2026, 5, 2),
        Kind = kind
    };

    internal static CalendarEventItem Event(string title = "Birthday", decimal? target = null,
        string? goalName = null, decimal? saved = null, bool yearly = true, string? notes = null) => new()
    {
        EventId = Guid.NewGuid(),
        Title = title,
        Notes = notes,
        IsYearly = yearly,
        SavingsTarget = target,
        SavingsGoalName = goalName,
        Saved = saved
    };
}
