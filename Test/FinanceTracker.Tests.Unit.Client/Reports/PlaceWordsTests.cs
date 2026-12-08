using System.Globalization;
using FinanceTracker.Client.Components.Reports;
using FinanceTracker.Contracts.Places;

namespace FinanceTracker.Tests.Unit.Client.Reports;

public class PlaceWordsTests
{
    [Test]
    [Arguments(1, "1 visit, on 5 Dec 2026")]
    [Arguments(2, "2 visits, last on 5 Dec 2026")]
    [Arguments(1200, "1,200 visits, last on 5 Dec 2026")]
    public async Task Visits_SaysHowOftenAndWhen(int visits, string expected)
    {
        // Arrange
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("en-GB");

        try
        {
            // Act
            string text = PlaceWords.Visits(Place("Corner Shop", visits));

            // Assert
            await Assert.That(text).IsEqualTo(expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Test]
    [Arguments("", true)]
    [Arguments("local", true)]
    [Arguments("CORNER", true)]
    [Arguments("cafe", false)]
    public async Task Matches_LooksAtTheNameAndTheBanksNames(string search, bool expected)
    {
        // Act
        bool matches = PlaceWords.Matches(Place("Local shop", 1, "Corner Shop"), search);

        // Assert
        await Assert.That(matches).IsEqualTo(expected);
    }

    [Test]
    public async Task SameAs_AfterARename_FindsItByTheBanksName()
    {
        // Arrange
        PlaceSummary before = Place("Corner Shop", 1);
        PlaceSummary renamed = Place("Local shop", 1, "Corner Shop");
        PlaceSummary other = Place("Bean Cafe", 1);

        // Act
        PlaceSummary? same = PlaceWords.SameAs([other, renamed], before);

        // Assert
        await Assert.That(same).IsSameReferenceAs(renamed);
    }

    [Test]
    public async Task RuleLink_EscapesTheName()
    {
        // Act
        string link = PlaceWords.RuleLink(Place("Fish & Chips", 1));

        // Assert
        await Assert.That(link).IsEqualTo("Rules/new?place=Fish%20%26%20Chips");
    }

    [Test]
    public async Task ResetLabel_MergedOrRenamed()
    {
        // Act
        string merged = PlaceWords.ResetLabel(Place("Corner Shop", 1, "Corner Shop", "Corner Shop Express"));
        string renamed = PlaceWords.ResetLabel(Place("Local shop", 1, "Corner Shop"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(merged).IsEqualTo("Take out");
            await Assert.That(renamed).IsEqualTo("Use this name");
        }
    }

    private static PlaceSummary Place(string name, int visits, params string[] bankNames) => new()
    {
        Name = name,
        Visits = visits,
        LastVisit = new DateOnly(2026, 12, 5),
        BankNames = bankNames.Length > 0 ? bankNames : [name]
    };
}
