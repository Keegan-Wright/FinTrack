using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Money;

namespace FinanceTracker.Tests.Unit.Client.Common;

public class CurrencyFormatterTests
{
    [Test]
    [Arguments(1234.5, "£1,234.50")]
    [Arguments(-14.86, "-£14.86")]
    [Arguments(0, "£0.00")]
    public async Task Format_UsesTheAppsCulture(decimal value, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string formatted = CurrencyFormatter.Format(value);

        // Assert
        await Assert.That(formatted).IsEqualTo(expected);
    }

    [Test]
    [Arguments("en-GB", 12.5, "GBP", "£12.50")]
    [Arguments("en-GB", 12.5, null, "£12.50")]
    [Arguments("en-GB", 12.5, "", "£12.50")]
    [Arguments("en-GB", 1234.5, "EUR", "EUR 1,234.50")]
    [Arguments("en-GB", -12.5, "eur", "-EUR 12.50")]
    [Arguments("de-DE", 12.5, "EUR", "12,50 €")]
    [Arguments("de-DE", -12.5, "GBP", "-12,50 GBP")]
    public async Task Format_InACurrency_UsesTheSymbolForTheAppsAndTheCodeForAnother(string cultureName,
        decimal value, string? currency, string expected)
    {
        // Arrange
        using CultureScope culture = new(cultureName);

        // Act
        string formatted = CurrencyFormatter.Format(value, currency);

        // Assert, the culture's spaces are no-break ones in some cultures, so compared as plain spaces
        await Assert.That(formatted.Replace('\u00A0', ' ').Replace('\u202F', ' ')).IsEqualTo(expected);
    }

    [Test]
    public async Task Format_WithoutPence_KeepsTheCode()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        string formatted = MoneyFormat.Format(1500m, "USD", "C0");

        // Assert
        await Assert.That(formatted).IsEqualTo("USD 1,500");
    }

    [Test]
    [Arguments("en-GB", "GBP")]
    [Arguments("de-DE", "EUR")]
    [Arguments("en-US", "USD")]
    public async Task AppCurrency_IsTheCulturesCountrys(string cultureName, string expected)
    {
        // Act
        string? code = AppCurrency.CodeFor(new CultureInfo(cultureName));

        // Assert
        await Assert.That(code).IsEqualTo(expected);
    }

    [Test]
    public async Task AppCurrency_ACultureWithoutACountry_IsntKnownSoEverythingCounts()
    {
        // Arrange
        using CultureScope culture = new("en");

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(AppCurrency.Code).IsNull();
            await Assert.That(AppCurrency.IsApps("EUR", CultureInfo.CurrentCulture)).IsTrue();
            await Assert.That(AppCurrency.CodeFor(CultureInfo.InvariantCulture)).IsNull();
        }
    }
}
