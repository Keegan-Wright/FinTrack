using System.Globalization;
using FinanceTracker.Contracts.Money;

namespace FinanceTracker.Tests.Unit.Client.Common;

public class OtherCurrenciesTests
{
    private static readonly CultureInfo British = new("en-GB");

    [Test]
    public async Task Of_LeavesOutTheAppsAndRepeats()
    {
        // Act
        IReadOnlyList<string> others = OtherCurrencies.Of(["GBP", "usd", null, "EUR", "USD", ""], British);

        // Assert
        await Assert.That(others).IsEquivalentTo(["EUR", "USD"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Of_NoCountryInTheCulture_LeavesOutNothing()
    {
        // Act
        IReadOnlyList<string> others = OtherCurrencies.Of(["GBP", "EUR"], CultureInfo.InvariantCulture);

        // Assert
        await Assert.That(others).IsEmpty();
    }

    [Test]
    [Arguments(new[] { "EUR" }, "Money in EUR isn't counted, as it isn't converted to GBP.")]
    [Arguments(new[] { "EUR", "USD" }, "Money in EUR and USD isn't counted, as it isn't converted to GBP.")]
    [Arguments(new[] { "CHF", "EUR", "USD" },
        "Money in CHF, EUR and USD isn't counted, as it isn't converted to GBP.")]
    [Arguments(new string[0], "")]
    public async Task Note_ListsThem(string[] currencies, string expected)
    {
        // Act
        string note = OtherCurrencies.Note(currencies, British);

        // Assert
        await Assert.That(note).IsEqualTo(expected);
    }
}
