using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Places;

namespace FinanceTracker.Tests.Unit.Domain.Places;

[Category("Domain")]
public class PlaceRenameTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Test]
    public async Task New_KeysOnTheBankName()
    {
        // Act
        PlaceRename rename = new(UserId, "Corner Shop", "  The corner shop ");

        // Assert
        await Assert.That(rename.Key).IsEqualTo("CORNERSHOP");
        await Assert.That(rename.Name).IsEqualTo("The corner shop");
    }

    [Test]
    [Arguments("")]
    [Arguments("  ")]
    [Arguments("***")]
    public void New_NameWithoutLettersOrDigits_Throws(string name) =>
        Assert.Throws<DomainRuleException>(() => _ = new PlaceRename(UserId, "Corner Shop", name));

    [Test]
    public void New_BankNameWithoutLettersOrDigits_Throws() =>
        Assert.Throws<DomainRuleException>(() => _ = new PlaceRename(UserId, "***", "Corner shop"));

    [Test]
    public void Rename_TooLong_Throws()
    {
        // Arrange
        PlaceRename rename = new(UserId, "Corner Shop", "Shop");

        // Act and assert
        Assert.Throws<DomainRuleException>(() => rename.Rename(new string('a', PlaceRename.MaxNameLength + 1)));
    }

    [Test]
    public async Task Namer_RenamedPlace_UsesTheUsersName()
    {
        // Arrange
        PlaceNamer namer = new([new PlaceRename(UserId, "CORNER SHOP", "Local shop")]);

        // Act
        string name = namer.NameOf("CARD PAYMENT TO CORNER SHOP ON 05 DEC");

        // Assert
        await Assert.That(name).IsEqualTo("Local shop");
    }

    [Test]
    public async Task Namer_TwoPlacesGivenOneName_AreMerged()
    {
        // Arrange
        PlaceNamer namer = new(
        [
            new PlaceRename(UserId, "Corner Shop", "Local shop"),
            new PlaceRename(UserId, "Corner Shop Express", "Local shop")
        ]);

        // Act
        string first = namer.NameOf("CORNER SHOP 1234");
        string second = namer.NameOf("CORNER SHOP EXPRESS 5678");

        // Assert
        await Assert.That(first).IsEqualTo(second);
    }

    [Test]
    public async Task Book_EachPersonNamesTheirOwn()
    {
        // Arrange
        Guid other = Guid.NewGuid();
        PlaceBook book = new([new PlaceRename(UserId, "Corner Shop", "Local shop")]);

        // Act
        string mine = book.For(UserId).NameOf("CORNER SHOP");
        string theirs = book.For(other).NameOf("CORNER SHOP");

        // Assert
        await Assert.That(mine).IsEqualTo("Local shop");
        await Assert.That(theirs).IsEqualTo(PlaceNames.Name("CORNER SHOP"));
    }
}
