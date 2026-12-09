using FinanceTracker.Client.Components.SettleUp;
using FinanceTracker.Contracts.SettleUp;

namespace FinanceTracker.Tests.Unit.Client.SettleUp;

public class SettleUpTextTests
{
    private static readonly DateOnly Day = new(2026, 12, 3);

    [Test]
    [Arguments(20, "Sam Smith owes you £20.00")]
    [Arguments(-7.5, "You owe Sam Smith £7.50")]
    [Arguments(0, "You're square with Sam Smith")]
    public async Task Balance_SaysWhoOwesWhom(double balance, string expected)
    {
        using CultureScope culture = new();

        string text = SettleUpText.Balance(Person((decimal)balance));

        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    public async Task Detail_ASharedPayment_SaysWhoseShareAndWhen()
    {
        using CultureScope culture = new();
        SettleUpEntry entry = Entry(SettleUpEntryKind.YouShared, 20m, note: "Half");

        string text = SettleUpText.Detail(Person(20m), entry);

        await Assert.That(text).IsEqualTo("Sam Smith's share of your payment, 3 December, Half");
    }

    [Test]
    public async Task Detail_SettledOnItsOwn_SaysSo()
    {
        using CultureScope culture = new();
        SettleUpEntry entry = Entry(SettleUpEntryKind.TheyPaid, 20m, automatic: true);

        string text = SettleUpText.Detail(Person(0m), entry);

        await Assert.That(text).IsEqualTo("Settled up on its own, 3 December");
    }

    [Test]
    [Arguments(SettleUpEntryKind.YouShared, "+£20.00")]
    [Arguments(SettleUpEntryKind.YouPaid, "+£20.00")]
    [Arguments(SettleUpEntryKind.TheyShared, "−£20.00")]
    [Arguments(SettleUpEntryKind.TheyPaid, "−£20.00")]
    public async Task Change_SaysWhichWayItMovesWhatsOwed(SettleUpEntryKind kind, string expected)
    {
        using CultureScope culture = new();

        await Assert.That(SettleUpText.Change(Entry(kind, 20m))).IsEqualTo(expected);
    }

    [Test]
    public async Task Offer_SaysWhatWhichWayAndWhen()
    {
        using CultureScope culture = new();

        string text = SettleUpText.Offer(Offer(15m, SettlementDirection.TheyPaid));

        await Assert.That(text).IsEqualTo("SAM SMITH, £15.00 in on 3 December");
    }

    /// <summary>
    /// Sam Smith, a household member who isn't linked.
    /// </summary>
    internal static SettleUpPerson Person(decimal balance, bool linked = false, List<SettleUpEntry>? entries = null,
        List<SettlementOffer>? offers = null) => new()
    {
        HouseholdMemberId = Guid.NewGuid(),
        Name = "Sam Smith",
        Balance = balance,
        IsLinked = linked,
        Entries = entries ?? [],
        Offers = offers ?? []
    };

    internal static SettleUpEntry Entry(SettleUpEntryKind kind, decimal amount, string? note = null,
        bool automatic = false, Guid? settlementId = null) => new()
    {
        Kind = kind,
        Amount = amount,
        On = Day,
        Description = "SUPERMARKET",
        Note = note,
        Automatic = automatic,
        SettlementId = settlementId
    };

    internal static SettlementOffer Offer(decimal amount, SettlementDirection direction) => new()
    {
        TransactionId = Guid.NewGuid(),
        Amount = amount,
        On = Day,
        Description = "SAM SMITH",
        Direction = direction
    };
}
