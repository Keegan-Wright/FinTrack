using Bunit;
using FinanceTracker.Ai.Client;
using FinanceTracker.Ai.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Ai;

[TUnit.Core.Category("AiModule")]
public class AiModelChoiceTests : ComponentTestBase
{
    [Test]
    [Arguments(true, "It also reads the text of your receipts")]
    [Arguments(false, "It can't see photos, so only receipts that are PDFs have their text read")]
    public async Task Render_SaysWhetherTheModelReadsReceiptPhotos(bool canSeeImages, string expected)
    {
        // Arrange
        Services.GetRequiredService<IAiModelService>().GetModelsAsync(Arg.Any<CancellationToken>())
            .Returns(new AiModels
            {
                Reachable = true,
                Models = [new AiModel { Name = "qwen3.5:9b", CanSeeImages = canSeeImages }],
                Default = "qwen3.5:9b"
            });

        // Act
        IRenderedComponent<AiModelChoice> cut = Render<AiModelChoice>();

        // Assert
        await Assert.That(cut.Markup).Contains(expected);
    }
}
