using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.OtherApps;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.OtherApps;

public class AppImportDialogTests : ComponentTestBase
{
    private static readonly ImportAccount Current = new() { Id = Guid.NewGuid(), Name = "Current", Bank = "Example" };
    private static readonly ImportAccount Savings = new() { Id = Guid.NewGuid(), Name = "Savings", Bank = "Example" };

    private readonly IImportsService _imports = Substitute.For<IImportsService>();
    private readonly List<AppImportOptions> _asked = [];
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    public AppImportDialogTests()
    {
        Services.AddSingleton(_imports);

        Services.AddSingleton<TimeProvider>(
            new FixedTimeProvider(new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc)));

        _imports.PreviewAppImportAsync("export.zip", Arg.Any<Stream>(), Arg.Any<AppImportOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                AppImportOptions options = Copy(call.ArgAt<AppImportOptions>(2));
                _asked.Add(options);

                return Preview(options);
            });
    }

    [Test]
    public async Task Opened_SaysWhatsInItAndWhatCant()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        await OpenAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Move from Actual Budget");
            await Assert.That(_dialogs.Markup).Contains("34 transactions, 1 Nov 2026 to 30 Nov 2026");
            await Assert.That(_dialogs.Markup).Contains("1 transaction, 1 Nov 2026").And.DoesNotContain("1 Nov 2026 to 1 Nov 2026");
            await Assert.That(_dialogs.Markup).Contains("20 new, 2 possibly here, 12 already here, 9 of them given");
            await Assert.That(_dialogs.Markup).Contains("Bring 1 budget, starting this month");
            await Assert.That(_dialogs.Markup).Contains("It won't rename the payee");
            await Assert.That(_dialogs.Markup).Contains("1 rule can't come over");
            await Assert.That(_dialogs.Markup).Contains("Groceries, Pay");
        }
    }

    [Test]
    public async Task ChoosingAnAccountAnotherHas_MovesItHere()
    {
        // Arrange
        await OpenAsync();

        // Act
        await ChooseAsync("Bring Pot into", "Current · Example");

        // Assert
        await Assert.That(_asked[^1].AccountIds).IsEquivalentTo(new Guid?[] { null, Current.Id });
    }

    [Test]
    public async Task LeavingBudgetsBehind_ReadsItAgainWithoutThem()
    {
        // Arrange
        await OpenAsync();

        // Act
        await _dialogs.FindAll(".mud-switch")
            .Single(static x => x.TextContent.Contains("1 budget", StringComparison.Ordinal))
            .QuerySelector("input")!.ChangeAsync(new() { Value = false });

        // Assert
        await Assert.That((_asked[^1].IncludeBudgets, _asked[^1].IncludeRules)).IsEqualTo((false, true));
    }

    [Test]
    public async Task BringItOver_ClosesWithWhatItDid()
    {
        // Arrange
        AppImportResult done = new() { Added = 20 };

        _imports.ImportFromAppAsync("export.zip", Arg.Any<Stream>(), Arg.Any<AppImportOptions>(),
            Arg.Any<CancellationToken>()).Returns(done);

        await OpenAsync();

        // Act
        await ButtonAsync("Bring it over");

        // Assert
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);
        await Assert.That(result?.Data).IsEqualTo(done);

        await _imports.Received(1).ImportFromAppAsync("export.zip", Arg.Any<Stream>(),
            Arg.Is<AppImportOptions>(static x => x.AccountIds.Count == 2 && x.AccountIds[0] == Current.Id),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AnExportItDoesntKnow_SaysSo_WithNothingToBringOver()
    {
        // Arrange
        _imports.PreviewAppImportAsync(default!, default!, default, default)
            .ThrowsAsyncForAnyArgs(new RuleBrokenException("That isn't an export FinTrack knows."));

        // Act
        await OpenAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("That isn't an export FinTrack knows.");
            await Assert.That(_dialogs.Markup).DoesNotContain("Bring it over");
        }
    }

    private static AppImportPreview Preview(AppImportOptions options) => new()
    {
        App = OtherApp.Actual,
        Accounts =
        [
            new AppImportAccount
            {
                Name = "Everyday", TransactionCount = 34, From = new DateOnly(2026, 11, 1),
                To = new DateOnly(2026, 11, 30),
                AccountId = options.AccountIds.Count == 0 ? Current.Id : options.AccountIds[0],
                NewCount = 20, PossiblyHereCount = 2, AlreadyHereCount = 12, TaggedCount = 9
            },
            new AppImportAccount
            {
                Name = "Pot", TransactionCount = 1, From = new DateOnly(2026, 11, 1), To = new DateOnly(2026, 11, 1),
                AccountId = options.AccountIds.Count == 0 ? null : options.AccountIds[1]
            }
        ],
        NewTags = ["Groceries", "Pay"],
        Budgets = [new AppImportBudget { Name = "Groceries", MonthlyLimit = 250m }],
        Rules = [new AppImportRule { Name = "Shop as Groceries", Without = "rename the payee" }],
        RulesLeftOut = [new AppLeftOut { Name = "Odd one", Reason = "It looks at notes" }]
    };

    private static AppImportOptions Copy(AppImportOptions options) => new()
    {
        AccountIds = [.. options.AccountIds],
        IncludeBudgets = options.IncludeBudgets,
        IncludeRules = options.IncludeRules,
        IncludePossible = options.IncludePossible
    };

    private async Task OpenAsync()
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();

        DialogParameters<AppImportDialog> parameters = new()
        {
            { x => x.Accounts, [Current, Savings] }, { x => x.FileName, "export.zip" }, { x => x.Content, [1, 2] }
        };

        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<AppImportDialog>(null, parameters));
        _dialogs.WaitForState(() => !_dialogs.Markup.Contains("Reading the export", StringComparison.Ordinal));
    }

    private Task ButtonAsync(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text).ClickAsync(new());

    private async Task ChooseAsync(string label, string choice)
    {
        await _dialogs.FindComponents<MudSelect<Guid?>>().Single(x => x.Instance.Label == label)
            .Find("div.mud-input-control").MouseDownAsync(new());

        await _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == choice).ClickAsync(new());
    }
}
