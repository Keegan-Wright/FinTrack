using FinanceTracker.Domain.SavedViews;

namespace FinanceTracker.Tests.Unit.Domain.SavedViews;

[Category("Domain")]
public class SavedViewTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Test]
    public async Task New_KeepsItsNameAndFilters()
    {
        // Act
        SavedView view = new(UserId, "Joint bills", "#period=last-3-months&tag=Bills");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(view.Name).IsEqualTo("Joint bills");
            await Assert.That(view.Link).IsEqualTo("#period=last-3-months&tag=Bills");
        }
    }

    [Test]
    public async Task New_NoFilters_IsAllowed() =>
        await Assert.That(new SavedView(UserId, "Everything", string.Empty).Link).IsEmpty();

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task New_BlankName_IsRefused(string name) =>
        await Assert.That(() => _ = new SavedView(UserId, name, "#tag=Bills")).Throws<ArgumentException>();

    [Test]
    public async Task New_NameTooLong_IsRefused() =>
        await Assert.That(() => _ = new SavedView(UserId, new string('a', SavedView.MaxNameLength + 1), "#tag=Bills"))
            .Throws<ArgumentException>();

    [Test]
    [Arguments("tag=Bills")]
    [Arguments("https://fintrack.example.test/Transactions#tag=Bills")]
    public async Task ChangeLink_NotAFilterLink_IsRefused(string link)
    {
        // Arrange
        SavedView view = new(UserId, "Joint bills", "#tag=Bills");

        // Act and assert
        await Assert.That(() => view.ChangeLink(link)).Throws<ArgumentException>();
    }

    [Test]
    public async Task ChangeLink_TooLong_IsRefused()
    {
        // Arrange
        SavedView view = new(UserId, "Joint bills", "#tag=Bills");

        // Act and assert
        await Assert.That(() => view.ChangeLink("#" + new string('a', SavedView.MaxLinkLength)))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task Pin_NoView_IsRefused() =>
        await Assert.That(() => _ = new SavedViewPin(UserId, Guid.Empty)).Throws<ArgumentOutOfRangeException>();
}
