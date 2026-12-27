using System.IO.Compression;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.OtherApps;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.OtherApps;

public class MoveSectionsTests : ComponentTestBase
{
    private readonly IExportsService _exports = Substitute.For<IExportsService>();
    private readonly IImportsService _imports = Substitute.For<IImportsService>();

    public MoveSectionsTests()
    {
        Services.AddSingleton(_exports);
        Services.AddSingleton(_imports);

        Services.AddSingleton<TimeProvider>(
            new FixedTimeProvider(new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc)));

        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Test]
    public async Task To_ChoosingAnApp_SaysWhatGoesAndHowToUseIt_ThenDownloads()
    {
        // Arrange
        _exports.GetAppExportSummaryAsync(OtherApp.Ynab, Arg.Any<CancellationToken>()).Returns(new AppExportSummary
        {
            App = OtherApp.Ynab, AccountCount = 2, TransactionCount = 340, BudgetCount = 1, RuleCount = 3,
            LeftOut = [new AppLeftOut { Name = "Trip", Reason = "It's a one-off budget" }]
        });

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<MoveToAppSection> cut =
            Render<MoveToAppSection>(static p => p.AddCascadingValue(new ApplicationState()));

        // Act
        await cut.Find("div.mud-input-control").MouseDownAsync(new());

        await popovers.WaitForElements(".mud-list-item").Single(static x => x.TextContent.Trim() == "YNAB")
            .ClickAsync(new());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("2 accounts, 340 transactions, 1 budget and 3 rules",
            StringComparison.Ordinal));

        await Assert.That(cut.Markup).Contains("1 budget or rule can't go");
        await Assert.That(cut.Markup).Contains("choose File import");

        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Download for YNAB").ClickAsync(new());

        await _exports.Received(1).WriteAppExportAsync(OtherApp.Ynab, Arg.Any<Stream>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task From_SeveralFiles_AreReadAsOneZip()
    {
        // Arrange
        List<string> names = [];

        _imports.PreviewAppImportAsync("transactions.csv", Arg.Any<Stream>(), Arg.Any<AppImportOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                using ZipArchive zip = new(call.ArgAt<Stream>(1), ZipArchiveMode.Read);
                names.AddRange(zip.Entries.Select(static x => x.Name));

                return new AppImportPreview { App = OtherApp.Firefly };
            });

        Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MoveFromAppSection> cut = Render<MoveFromAppSection>(static p => p.Add(x => x.Accounts, []));

        // Act
        // The section waits on the dialog, so the files are chosen alongside and the dialog closed once seen
        Task choosing = Task.Run(() => cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromText("one", "transactions.csv"),
            InputFileContent.CreateFromText("two", "rules.csv")));

        // Assert
        dialogs.WaitForState(() => dialogs.Markup.Contains("Move from Firefly III", StringComparison.Ordinal));
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Close").ClickAsync(new());
        await choosing.WaitAsync(TestTimeouts.Wait);
        await Assert.That(names).IsEquivalentTo(["transactions.csv", "rules.csv"]);
    }

    [Test]
    [Arguments(34, 0, 5, 1, 2, "34 transactions, 5 tags, 1 budget and 2 rules brought over")]
    [Arguments(0, 1, 0, 0, 0, "1 transaction already here updated")]
    [Arguments(1, 1200, 0, 0, 0, "1 transaction brought over, 1,200 transactions already here updated")]
    public async Task BroughtOver_SaysWhatItDid(int added, int tagged, int tags, int budgets, int rules,
        string expected)
    {
        // Arrange
        using CultureScope culture = new();

        AppImportResult result = new()
        {
            Added = added, Tagged = tagged, Tags = tags, Budgets = budgets, Rules = rules
        };

        // Act and assert
        await Assert.That(OtherAppText.BroughtOver(result)).IsEqualTo(expected);
    }
}
