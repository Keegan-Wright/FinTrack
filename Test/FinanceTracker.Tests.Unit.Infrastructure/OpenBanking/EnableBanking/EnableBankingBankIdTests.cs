using FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking.EnableBanking;

public class EnableBankingBankIdTests
{
    [Test]
    public async Task Parse_WhatToStringGave_IsTheSameBank()
    {
        // Arrange
        EnableBankingBankId bank = new("FI", "Example Bank");

        // Act
        EnableBankingBankId parsed = EnableBankingBankId.Parse(bank.ToString());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bank.ToString()).IsEqualTo("FI:Example Bank");
            await Assert.That(parsed).IsEqualTo(bank);
        }
    }

    [Test]
    public async Task Parse_NameWithTheSeparator_KeepsItInTheName()
    {
        // Act
        EnableBankingBankId parsed = EnableBankingBankId.Parse("SE:Example: Savings");

        // Assert
        await Assert.That(parsed).IsEqualTo(new EnableBankingBankId("SE", "Example: Savings"));
    }

    [Test]
    [Arguments("example-bank")]
    [Arguments(":Example Bank")]
    [Arguments("FI:")]
    public async Task Parse_NotAnEnableBankingBank_Throws(string providerId) =>
        await Assert.That(() => EnableBankingBankId.Parse(providerId)).Throws<ArgumentException>();
}
