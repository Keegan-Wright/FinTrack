using FinanceTracker.Client.Components.Connections;

namespace FinanceTracker.Tests.Unit.Client.Connections;

public class BankNamesTests
{
    [Test]
    [Arguments("Lloyds", "Lloyds Bank", true)]
    [Arguments("Lloyds Bank", "lloyds", true)]
    [Arguments("Abtsgmünder Bank -Raiffeisen", "Abtsgmünder Bank Raiffeisen", true)]
    [Arguments("Monzo", "Lloyds Bank", false)]
    [Arguments("", "Lloyds", false)]
    public async Task AreAlike_WhenOneNameHoldsTheOther(string first, string second, bool expected) =>
        await Assert.That(BankNames.AreAlike(first, second)).IsEqualTo(expected);
}
