using Bunit;
using FinanceTracker.Ai.Client;
using FinanceTracker.Ai.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Ai;

[TUnit.Core.Category("AiModule")]
public class AiProfileSectionTests : ComponentTestBase
{
    [Test]
    public async Task Render_AiOff_SaysItIsNotSetUp()
    {
        // Act
        IRenderedComponent<AiProfileSection> cut = RenderSection(new AiStatus());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("AI isn't set up on this install yet");
            await Assert.That(cut.Markup).DoesNotContain("Use AI");
        }
    }

    [Test]
    public async Task Render_AiOnWithNothingToUse_SaysSo()
    {
        // Act
        IRenderedComponent<AiProfileSection> cut = RenderSection(new AiStatus { AiEnabled = true });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("nothing to use it with yet");
            await Assert.That(cut.Markup).DoesNotContain("Use AI");
        }
    }

    [Test]
    [Arguments(true, false)]
    [Arguments(false, true)]
    [Arguments(true, true)]
    public async Task Render_TurnedOn_ShowsOnlyWhatTheInstallHasOn(bool chat, bool mcp)
    {
        // Act
        IRenderedComponent<AiProfileSection> cut = RenderSection(new AiStatus
        {
            AiEnabled = true, ChatEnabled = chat, McpEnabled = mcp, OptedIn = true
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Use AI");
            await Assert.That(cut.FindComponents<AiModelChoice>().Count).IsEqualTo(chat ? 1 : 0);
            await Assert.That(cut.FindComponents<AiMcpSetup>().Count).IsEqualTo(mcp ? 1 : 0);

            await Assert.That(cut.Markup.Contains("this install's own AI server", StringComparison.Ordinal))
                .IsEqualTo(chat);
        }
    }

    [Test]
    public async Task Render_NotTurnedOn_ShowsNothingToSetUp()
    {
        // Act
        IRenderedComponent<AiProfileSection> cut = RenderSection(new AiStatus
        {
            AiEnabled = true, ChatEnabled = true, McpEnabled = true
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Use AI");
            await Assert.That(cut.FindComponents<AiModelChoice>()).IsEmpty();
            await Assert.That(cut.FindComponents<AiMcpSetup>()).IsEmpty();
        }
    }

    private IRenderedComponent<AiProfileSection> RenderSection(AiStatus status)
    {
        Services.GetRequiredService<IAiService>().GetStatusAsync(Arg.Any<CancellationToken>()).Returns(status);

        return Render<AiProfileSection>();
    }
}
