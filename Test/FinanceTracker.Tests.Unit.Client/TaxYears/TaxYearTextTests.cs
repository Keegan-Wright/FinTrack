using FinanceTracker.Client.Components.TaxYears;
using FinanceTracker.Contracts.TaxYears;

namespace FinanceTracker.Tests.Unit.Client.TaxYears;

public class TaxYearTextTests
{
    [Test]
    public async Task NameAndDates_ReadAsTheTaxYear()
    {
        // Arrange
        using CultureScope culture = new();
        TaxYearSummary year = TaxYearSummaries.Current();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(TaxYearText.Name(year)).IsEqualTo("2026 to 2027");
            await Assert.That(TaxYearText.Dates(year)).IsEqualTo("6 Apr 2026 – 5 Apr 2027");
        }
    }

    [Test]
    [Arguments(5_000, 20_000, 0.25)]
    [Arguments(25_000, 20_000, 1)]
    [Arguments(0, 0, 0)]
    [Arguments(10, 0, 1)]
    public async Task Used_IsAShareOfTheAllowance(int used, int allowance, double expected) =>
        await Assert.That(TaxYearText.Used(used, allowance)).IsEqualTo(expected);

    [Test]
    public async Task IsaLeft_ThisYear_SaysWhatsLeftAndBy()
    {
        // Arrange
        using CultureScope culture = new();

        // Act, Assert
        await Assert.That(TaxYearText.IsaLeft(TaxYearSummaries.Current()))
            .IsEqualTo("£5,000.00 left to pay in by 5 Apr 2027.");
    }

    [Test]
    public async Task IsaLeft_AYearThatsOver_SaysItDoesntCarryOver()
    {
        // Arrange
        using CultureScope culture = new();

        // Act, Assert
        await Assert.That(TaxYearText.IsaLeft(TaxYearSummaries.Before()))
            .IsEqualTo("£20,000.00 wasn't used. An ISA allowance doesn't carry over.");
    }

    [Test]
    public async Task IsaLeft_Over_SaysByHowMuch()
    {
        // Arrange
        using CultureScope culture = new();
        TaxYearSummary year = TaxYearSummaries.Current();
        TaxYearSummary over = new()
        {
            StartYear = year.StartYear, Start = year.Start, End = year.End, IsCurrent = true,
            IsaAllowance = 20_000m, IsaPaidIn = 21_000m, IsaAccounts = year.IsaAccounts,
            SavingsAllowance = year.SavingsAllowance, InterestEarned = 0m, InterestAccounts = []
        };

        // Act, Assert
        await Assert.That(TaxYearText.IsaLeft(over))
            .IsEqualTo("£1,000.00 over the allowance. Check with your ISA providers.");
    }

    [Test]
    public async Task InterestLeft_UnderAndOver_SayWhereItStands()
    {
        // Arrange
        using CultureScope culture = new();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(TaxYearText.InterestLeft(TaxYearSummaries.Current()))
                .IsEqualTo("£600.00 more can be earned before tax may be due.");

            await Assert.That(TaxYearText.InterestLeft(TaxYearSummaries.Before()))
                .IsEqualTo("£200.00 over your allowance, so tax may be due on it.");

            await Assert.That(TaxYearText.InterestOver(TaxYearSummaries.Before())).IsTrue();
        }
    }

    [Test]
    public async Task AccountCaption_Joint_SaysItsYourHalf()
    {
        // Arrange
        TaxYearSummary year = TaxYearSummaries.Current();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(TaxYearText.AccountCaption(year.InterestAccounts[1]))
                .IsEqualTo("Joint account, your half");

            await Assert.That(TaxYearText.AccountCaption(year.InterestAccounts[0])).IsNull();
        }
    }

    [Test]
    public async Task IsaAssetCaption_SaysWhatWasPaidInElsewhere()
    {
        // Arrange
        using CultureScope culture = new();
        TaxYearIsaAsset none = new() { AssetId = Guid.NewGuid(), Name = "Stocks ISA", Amount = 0m, PaidElsewhere = 0m };

        // Act, Assert
        using (Assert.Multiple())
        {
            await Assert.That(TaxYearText.IsaAssetCaption(none)).IsEqualTo("On Assets");

            await Assert.That(TaxYearText.IsaAssetCaption(new TaxYearIsaAsset
                    { AssetId = none.AssetId, Name = none.Name, Amount = 2_000m, PaidElsewhere = 1_500m }))
                .IsEqualTo("On Assets, £1,500.00 paid in elsewhere");
        }
    }
}
