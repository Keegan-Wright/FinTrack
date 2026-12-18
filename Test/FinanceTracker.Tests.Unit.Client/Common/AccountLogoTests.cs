using Bunit;
using FinanceTracker.Client.Common.Components;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Common;

public class AccountLogoTests : ComponentTestBase
{
    [Test]
    public async Task Render_WithSvgBytes_EmbedsThemAsADataUri()
    {
        // Arrange
        byte[] logo = "<svg/>"u8.ToArray();

        // Act
        IRenderedComponent<AccountLogo> cut = Render<AccountLogo>(p => p.Add(x => x.Logo, logo));

        // Assert
        await Assert.That(cut.Find("img").GetAttribute("src"))
            .IsEqualTo($"data:image/svg+xml;base64,{Convert.ToBase64String(logo)}");
    }

    [Test]
    public async Task Render_WithAUrl_PrefersItToTheBytes()
    {
        // Act
        IRenderedComponent<AccountLogo> cut = Render<AccountLogo>(p => p
            .Add(x => x.Logo, "<svg/>"u8.ToArray())
            .Add(x => x.Src, "https://example.com/bank.svg"));

        // Assert
        await Assert.That(cut.Find("img").GetAttribute("src")).IsEqualTo("https://example.com/bank.svg");
    }

    [Test]
    public async Task Render_WithPngBytes_EmbedsThemAsAPng()
    {
        // Arrange
        byte[] logo = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

        // Act
        IRenderedComponent<AccountLogo> cut = Render<AccountLogo>(p => p.Add(x => x.Logo, logo));

        // Assert
        await Assert.That(cut.Find("img").GetAttribute("src"))
            .IsEqualTo($"data:image/png;base64,{Convert.ToBase64String(logo)}");
    }

    [Test]
    [Arguments(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [Arguments(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, "image/gif")]
    [Arguments(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [Arguments(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, "image/svg+xml")]
    public async Task MediaTypeOf_TellsTheFormatFromItsFirstBytes(byte[] image, string expected) =>
        await Assert.That(AccountLogo.MediaTypeOf(image)).IsEqualTo(expected);

    [Test]
    public async Task Render_WithNoLogo_ShowsAnEmptyTileRatherThanABrokenImage()
    {
        // Act
        IRenderedComponent<AccountLogo> cut = Render<AccountLogo>(p => p.Add(x => x.Src, string.Empty));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("img")).IsEmpty();
            await Assert.That(cut.FindAll(".ft-logo--empty").Count).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_WithNoLogoAndAnIcon_ShowsTheIconInTheTile()
    {
        // Act
        IRenderedComponent<AccountLogo> cut = Render<AccountLogo>(p => p
            .Add(x => x.Src, string.Empty)
            .Add(x => x.Icon, Icons.Material.Outlined.AccountBalance));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("img")).IsEmpty();
            await Assert.That(cut.FindAll(".ft-logo--icon svg").Count).IsEqualTo(1);
        }
    }
}
