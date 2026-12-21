using FinanceTracker.Client.Components.MoneyOwed;
using FinanceTracker.Contracts.MoneyOwed;

namespace FinanceTracker.Tests.Unit.Client.MoneyOwed;

public class MoneyOwedTextTests
{
    private static readonly DateOnly PaidOn = new(2026, 12, 1);

    [Test]
    public async Task What_WithAndWithoutWhoFrom()
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(MoneyOwedText.What(Owed(from: "Sam"))).IsEqualTo("£30.00 from Sam");
            await Assert.That(MoneyOwedText.What(Owed())).IsEqualTo("£30.00 back");
        }
    }

    [Test]
    public async Task State_EachWayItCanBe()
    {
        // Arrange
        using CultureScope culture = new();
        DateOnly backOn = PaidOn.AddDays(5);

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(MoneyOwedText.State(Owed())).IsEqualTo("Due back by 15 December");
            await Assert.That(MoneyOwedText.State(Owed(late: true))).IsEqualTo("Was due back by 15 December");
            await Assert.That(MoneyOwedText.State(Owed(backOn: backOn))).IsEqualTo("Came in on 6 December");

            await Assert.That(MoneyOwedText.State(Owed(backOn: backOn, backDescription: "SAM SMITH")))
                .IsEqualTo("Came in on 6 December as SAM SMITH");

            await Assert.That(MoneyOwedText.State(Owed(backOn: backOn, tickedOff: true)))
                .IsEqualTo("Ticked off on 6 December");
        }
    }

    [Test]
    public async Task For_SaysThePayment()
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        await Assert.That(MoneyOwedText.For(Owed())).IsEqualTo("For CONCERT TICKETS, £60.00 on 1 December");
    }

    [Test]
    public async Task Choice_SaysTheMoneyIn()
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        await Assert.That(MoneyOwedText.Choice(MoneyBackDialogTests.Choice("SAM SMITH", 30m)))
            .IsEqualTo("SAM SMITH, £30.00 on 3 December");
    }

    internal static OwedMoney Owed(string? from = null, bool late = false, DateOnly? backOn = null,
        bool tickedOff = false, string? backDescription = null, Guid? backTransactionId = null) => new()
    {
        Id = Guid.NewGuid(),
        TransactionId = Guid.NewGuid(),
        Description = "CONCERT TICKETS",
        PaidOn = PaidOn,
        Paid = 60m,
        Amount = 30m,
        From = from,
        DueOn = PaidOn.AddDays(14),
        BackOn = backOn,
        BackTransactionId = backTransactionId,
        BackDescription = backDescription,
        TickedOff = tickedOff,
        IsLate = late
    };
}
