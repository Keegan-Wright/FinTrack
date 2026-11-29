#if FINTRACK_AI
using Bunit;
using FinanceTracker.Ai.Client.Chat;

namespace FinanceTracker.Tests.Unit.Client.Ai;

public class AiMarkdownTests : ComponentTestBase
{
    [Test]
    [TUnit.Core.Category("AiModule")]
    [Arguments("[here](https://evil.example.test)", "here")]
    [Arguments("[here](javascript:alert(1))", "here")]
    [Arguments("![pixel](https://evil.example.test/p.png)", "pixel")]
    [Arguments("[ref]\n\n[ref]: https://evil.example.test", "ref")]
    [Arguments("<https://evil.example.test>", "https://evil.example.test")]
    [Arguments("https://evil.example.test", "https://evil.example.test")]
    [Arguments("<img src=x onerror=alert(1)>", "<img src=x onerror=alert(1)>")]
    [Arguments("<script>alert(1)</script>", "<script>alert(1)</script>")]
    [Arguments("a <a href=\"https://evil.example.test\">b</a>", "a <a href=\"https://evil.example.test\">b</a>")]
    public async Task Render_AnythingThatCouldReachOutside_IsOnlyText(string text, string expected)
    {
        // Act
        IRenderedComponent<AiMarkdown> cut = Render<AiMarkdown>(p => p.Add(x => x.Text, text));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("a, img, script, iframe, style, [href], [src]")).IsEmpty();
            await Assert.That(cut.Find(".ai-markdown").TextContent.Trim()).IsEqualTo(expected);
        }
    }

    [Test]
    [TUnit.Core.Category("AiModule")]
    [Arguments("**a**", "strong", "a")]
    [Arguments("*a*", "em", "a")]
    [Arguments("`a`", "code", "a")]
    [Arguments("# a", ".ai-markdown__heading", "a")]
    [Arguments("- a", "ul > li", "a")]
    [Arguments("1. a", "ol > li", "a")]
    [Arguments("> a", "blockquote", "a")]
    [Arguments("```\na\n```", "pre > code", "a")]
    [Arguments("| b |\n|---|\n| a |", "td", "a")]
    [Arguments("| a |\n|---|\n| b |", "th", "a")]
    public async Task Render_Markdown_IsDrawn(string text, string selector, string expected)
    {
        // Act
        IRenderedComponent<AiMarkdown> cut = Render<AiMarkdown>(p => p.Add(x => x.Text, text));

        // Assert
        await Assert.That(cut.Find(selector).TextContent.Trim()).IsEqualTo(expected);
    }

    [Test]
    [TUnit.Core.Category("AiModule")]
    public async Task Render_TextGrows_DrawsTheRest()
    {
        // Arrange
        IRenderedComponent<AiMarkdown> cut = Render<AiMarkdown>(p => p.Add(x => x.Text, "You owe"));

        // Act
        cut.Render(p => p.Add(x => x.Text, "You owe 4,200."));

        // Assert
        await Assert.That(cut.Find("p").TextContent).IsEqualTo("You owe 4,200.");
    }
}
#endif
