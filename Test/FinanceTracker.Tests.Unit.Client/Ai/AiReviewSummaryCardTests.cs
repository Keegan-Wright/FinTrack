using System.Net;
using Bunit;
using FinanceTracker.Ai.Client;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Reviews;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.Ai;

[TUnit.Core.Category("AiModule")]
public class AiReviewSummaryCardTests : ComponentTestBase
{
    private readonly IAiReviewSummaryService _summaryService = Substitute.For<IAiReviewSummaryService>();

    public AiReviewSummaryCardTests() => Services.AddSingleton(_summaryService);

    [Test]
    public async Task Render_ChatOff_ShowsNothing()
    {
        // Act
        IRenderedComponent<AiReviewSummaryCard> cut = RenderCard(new AiStatus { AiEnabled = true });

        // Assert
        await Assert.That(cut.Markup.Trim()).IsEmpty();
    }

    [Test]
    public async Task WriteASummary_Clicked_ShowsWhatItWroteAndWhichModel()
    {
        // Arrange
        _summaryService.WriteAsync(Arg.Any<WriteReviewSummary>(), Arg.Any<CancellationToken>())
            .Returns(new AiReviewSummary { Text = "October went well.", Model = "sample-model" });

        IRenderedComponent<AiReviewSummaryCard> cut = RenderCard(CanChat());

        // Act
        await cut.InvokeAsync(() => WriteButton(cut).Click());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("October went well.", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Written by sample-model");

            await _summaryService.Received(1).WriteAsync(
                Arg.Is<WriteReviewSummary>(x => x.Year == 2026 && x.Month == 10 && !x.TaxYear),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task WriteASummary_AiBusy_SaysToTryAgainOnceItsDone()
    {
        // Arrange
        _summaryService.WriteAsync(Arg.Any<WriteReviewSummary>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Busy", null, HttpStatusCode.Conflict));

        IRenderedComponent<AiReviewSummaryCard> cut = RenderCard(CanChat());

        // Act
        await cut.InvokeAsync(() => WriteButton(cut).Click());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("still answering something else", StringComparison.Ordinal));
    }

    [Test]
    public async Task OtherMonth_AfterASummary_ClearsIt()
    {
        // Arrange
        _summaryService.WriteAsync(Arg.Any<WriteReviewSummary>(), Arg.Any<CancellationToken>())
            .Returns(new AiReviewSummary { Text = "October went well.", Model = "sample-model" });

        IRenderedComponent<AiReviewSummaryCard> cut = RenderCard(CanChat());
        await cut.InvokeAsync(() => WriteButton(cut).Click());
        cut.WaitForState(() => cut.Markup.Contains("October went well.", StringComparison.Ordinal));

        // Act
        cut.Render(p => p.Add(x => x.Month, 9));

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("October went well.");
    }

    private static AiStatus CanChat() => new() { AiEnabled = true, ChatEnabled = true, OptedIn = true };

    private static AngleSharp.Dom.IElement WriteButton(IRenderedComponent<AiReviewSummaryCard> cut) =>
        cut.FindAll("button").Single(x => x.TextContent.Contains("Write a summary"));

    private IRenderedComponent<AiReviewSummaryCard> RenderCard(AiStatus status)
    {
        Services.GetRequiredService<IAiService>().GetStatusAsync(Arg.Any<CancellationToken>()).Returns(status);

        return Render<AiReviewSummaryCard>(p =>
            p.Add(x => x.Year, 2026).Add(x => x.Month, 10).Add(x => x.TaxYear, false));
    }
}
