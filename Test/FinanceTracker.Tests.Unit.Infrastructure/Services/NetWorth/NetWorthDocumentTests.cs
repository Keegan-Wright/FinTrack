using System.Text;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Tests.Unit.Shared;
using QuestPDF.Fluent;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.NetWorth;

public class NetWorthDocumentTests
{
    [Test]
    public async Task GeneratePdf_WithHistoryAndOtherCurrencies_LaysOut()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        byte[] pdf = new NetWorthDocument(History(), new DateOnly(2026, 12, 21)).GeneratePdf();

        // Assert
        await Assert.That(Encoding.ASCII.GetString(pdf, 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task GeneratePdf_NoHistory_StillLaysOut()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        byte[] pdf = new NetWorthDocument(new NetWorthHistory(), new DateOnly(2026, 12, 21)).GeneratePdf();

        // Assert
        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    /// <summary>
    /// Three months of days, an account, a debt and an asset, and euros not counted.
    /// </summary>
    internal static NetWorthHistory History()
    {
        List<NetWorthPoint> points = [];

        for (DateOnly day = new(2026, 9, 21); day <= new DateOnly(2026, 12, 21); day = day.AddDays(1))
        {
            decimal assets = 250_000m + day.DayOfYear;

            points.Add(new NetWorthPoint { Date = day, Assets = assets, Liabilities = 180_000m,
                NetWorth = assets - 180_000m });
        }

        return new NetWorthHistory
        {
            Points = points,
            ChangeThisMonth = 21m,
            Breakdown =
            [
                new NetWorthItem { Name = "Home", Kind = NetWorthItemKind.Asset, Amount = 250_000m },
                new NetWorthItem { Name = "Current account", Kind = NetWorthItemKind.Account, Amount = 1_356m },
                new NetWorthItem { Name = "Mortgage", Kind = NetWorthItemKind.Debt, Amount = -180_000m }
            ],
            InOtherCurrencies =
            [
                new NetWorthItem { Name = "Euros", Kind = NetWorthItemKind.Account, Amount = 300m, Currency = "EUR" }
            ]
        };
    }
}
