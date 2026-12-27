using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Client.PayPeriods;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using YourDataPage = FinanceTracker.Client.Pages.Settings.YourData;

namespace FinanceTracker.Tests.Unit.Client.Exports;

public class YourDataPageTests : ComponentTestBase
{
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly IPayPeriodsService _payPeriodsService = Substitute.For<IPayPeriodsService>();
    private readonly IImportsService _importsService = Substitute.For<IImportsService>();
    private readonly ApplicationState _applicationState = new();

    private static readonly Guid CurrentId = Guid.NewGuid();

    public YourDataPageTests()
    {
        AddBunitPersistentComponentState();
        AddAuthorization().SetAuthorized("someone");
        Services.AddSingleton(_exportsService);
        Services.AddSingleton(_payPeriodsService);
        Services.AddSingleton(_importsService);

        _importsService.GetImportAccountsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new ImportAccount { Id = CurrentId, Name = "Current", Bank = "Example" },
            new ImportAccount { Id = Guid.NewGuid(), Name = "Card", Bank = "Example", IsCard = true }
        ]);

        _importsService.GetImportsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddScoped<IValidator<ExportBackup>, ExportBackupValidator>();
        // Paid on 30 October, so today, 4 November, is in November's period
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.FromPayToPay());

        // The oldest transaction came in September's period
        _exportsService.GetStatementPeriodsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            Period(2026, 10, 30, 2026, 11, 26, 11),
            Period(2026, 9, 30, 2026, 10, 29, 10),
            Period(2026, 8, 28, 2026, 9, 29, 9)
        ]);

        Services.AddSingleton<TimeProvider>(
            new FixedTimeProvider(new DateTime(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc)));

        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Render_WarnsTheBackupIsNotEncrypted()
    {
        // Act
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Find(".mud-alert").TextContent).Contains("The backup isn't encrypted");
    }

    [Test]
    public async Task ProtectBackup_ShowsThePasswordFieldsAndTheRuleInsteadOfTheWarning()
    {
        // Arrange
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await ProtectAsync(cut);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("label").Select(static x => x.TextContent.Trim()))
                .Contains("Password").And.Contains("Confirm password");

            await Assert.That(cut.Markup).Contains(BackupPasswordRules.Hint);
            await Assert.That(cut.Markup).Contains("can't be recovered");
            await Assert.That(cut.FindAll(".mud-alert")).IsEmpty();
        }
    }

    [Test]
    public async Task DownloadBackup_Protected_SendsThePasswordThenClearsTheFields()
    {
        // Arrange
        const string password = "Placeholder backup password";
        IRenderedComponent<YourDataPage> cut = RenderPage();
        await ProtectAsync(cut);
        await Field(cut, "Password").ChangeAsync(new() { Value = password });
        await Field(cut, "Confirm password").ChangeAsync(new() { Value = password });

        // Act
        await cut.InvokeAsync(() => DownloadButton(cut).Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));

        using (Assert.Multiple())
        {
            await _exportsService.Received(1).WriteBackupAsync(
                Arg.Is<ExportBackup>(static x => x.Password == password && x.ConfirmPassword == password),
                Arg.Any<Stream>(), Arg.Any<CancellationToken>());

            await Assert.That(Field(cut, "Password").GetAttribute("value") ?? string.Empty).IsEmpty();
            await Assert.That(Field(cut, "Confirm password").GetAttribute("value") ?? string.Empty).IsEmpty();
        }
    }

    [Test]
    public async Task DownloadBackup_ProtectedWithATooShortPassword_SaysWhyAndDownloadsNothing()
    {
        // Arrange
        string password = new('a', BackupPasswordRules.MinimumLength - 1);
        IRenderedComponent<YourDataPage> cut = RenderPage();
        await ProtectAsync(cut);
        await Field(cut, "Password").ChangeAsync(new() { Value = password });
        await Field(cut, "Confirm password").ChangeAsync(new() { Value = password });

        // Act
        await cut.InvokeAsync(() => DownloadButton(cut).Click());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains(BackupPasswordRules.TooShort, StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await _exportsService.DidNotReceive().WriteBackupAsync(Arg.Any<ExportBackup>(), Arg.Any<Stream>(),
                Arg.Any<CancellationToken>());

            await Assert.That(JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile")).IsFalse();
        }
    }

    [Test]
    public async Task DownloadBackup_SavesItAsAZip()
    {
        // Arrange
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => DownloadButton(cut).Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));
        JSRuntimeInvocation saved = JSInterop.Invocations.Single(static x => x.Identifier == "ftDownloadFile");

        using (Assert.Multiple())
        {
            await _exportsService.Received(1).WriteBackupAsync(Arg.Is<ExportBackup>(static x => x.Password == null),
                Arg.Any<Stream>(), Arg.Any<CancellationToken>());

            await Assert.That(saved.Arguments[0]).IsEqualTo("fintrack-backup-2026-11-04.zip");
            await Assert.That(saved.Arguments[1]).IsEqualTo("application/zip");
        }
    }

    [Test]
    public async Task DownloadBackup_WithDocuments_AsksForThem()
    {
        // Arrange
        IRenderedComponent<YourDataPage> cut = RenderPage();
        await TurnOnAsync(cut, "Include documents");

        // Act
        await cut.InvokeAsync(() => DownloadButton(cut).Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));

        await _exportsService.Received(1).WriteBackupAsync(
            Arg.Is<ExportBackup>(static x => x.IncludeDocuments && x.Password == null), Arg.Any<Stream>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DownloadBackup_LeavesDocumentsOutUnlessAsked()
    {
        // Arrange
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => DownloadButton(cut).Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));

        await _exportsService.Received(1).WriteBackupAsync(Arg.Is<ExportBackup>(static x => !x.IncludeDocuments),
            Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DownloadBackup_WhenItFails_SaysSoAndCanBeTriedAgain()
    {
        // Arrange
        _exportsService.WriteBackupAsync(Arg.Any<ExportBackup>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("The server didn't answer"));

        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => DownloadButton(cut).Click());

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("Couldn't make your backup, try again"));

        using (Assert.Multiple())
        {
            await Assert.That(JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile")).IsFalse();
            await Assert.That(DownloadButton(cut).HasAttribute("disabled")).IsFalse();
        }
    }

    [Test]
    public async Task DownloadStatement_BrowserCantSaveIt_SaysSo()
    {
        // Arrange
        JSInterop.SetupVoid("ftDownloadFile", static _ => true).SetException(new JSException("SecurityError"));
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => Button(cut, "Download statement").Click());

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("make your statement", StringComparison.Ordinal));
    }

    [Test]
    public async Task DownloadStatement_IsTheLastWholePayPeriodToStartWith()
    {
        // Arrange
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => Button(cut, "Download statement").Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));
        JSRuntimeInvocation saved = JSInterop.Invocations.Single(static x => x.Identifier == "ftDownloadFile");

        using (Assert.Multiple())
        {
            await _exportsService.Received(1).WriteStatementAsync(2026, 10, Arg.Any<Stream>(),
                Arg.Any<CancellationToken>());

            await Assert.That(saved.Arguments[0]).IsEqualTo("fintrack-statement-2026-10.pdf");
            await Assert.That(saved.Arguments[1]).IsEqualTo("application/pdf");
        }
    }

    [Test]
    public async Task DownloadStatement_TheChosenPayPeriod()
    {
        // Arrange
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourDataPage> cut = RenderPage();
        await cut.Find(".ft-your-data__period").MouseDownAsync(new MouseEventArgs());

        IElement soFar = popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(static x => x.TextContent.Trim() == "November 2026, so far");

        await soFar.ClickAsync(new MouseEventArgs());

        // Act
        await cut.InvokeAsync(() => Button(cut, "Download statement").Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));

        await _exportsService.Received(1).WriteStatementAsync(2026, 11, Arg.Any<Stream>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task StatementPeriods_AreOnlyThoseWithTransactions()
    {
        // Arrange
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await cut.Find(".ft-your-data__period").MouseDownAsync(new MouseEventArgs());

        // Assert
        IEnumerable<string> names = popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Select(static x => x.TextContent.Trim());

        await Assert.That(names).IsEquivalentTo(["November 2026, so far", "October 2026", "September 2026"]);
    }

    [Test]
    public async Task StatementPeriod_ShowsTheDaysItCovers()
    {
        // Arrange, the month's short name differs between ICU versions, e.g. Sep or Sept
        using CultureScope culture = new();

        string expected = $"{new DateOnly(2026, 9, 30).ToString("d MMM yyyy", CultureInfo.CurrentCulture)} to " +
                          $"{new DateOnly(2026, 10, 29).ToString("d MMM yyyy", CultureInfo.CurrentCulture)}";

        // Act
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Find(".ft-your-data__period").TextContent).Contains(expected);
    }

    [Test]
    public async Task DownloadStatement_WhenItFails_SaysSo()
    {
        // Arrange
        _exportsService.WriteStatementAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("The server didn't answer"));

        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => Button(cut, "Download statement").Click());

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("Couldn't make your statement, try again"));
        await Assert.That(JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile")).IsFalse();
    }

    private static PayPeriod Period(int startYear, int startMonth, int startDay, int endYear, int endMonth,
        int endDay, int month) => new()
    {
        Start = new DateOnly(startYear, startMonth, startDay),
        End = new DateOnly(endYear, endMonth, endDay),
        Month = new DateOnly(2026, month, 1)
    };

    [Test]
    public async Task Import_NoAccountsToImportInto_SaysToConnectABankFirst()
    {
        // Arrange
        _importsService.GetImportAccountsAsync(Arg.Any<CancellationToken>()).Returns([]);

        // Act
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Connect a bank first, then import into its accounts.");
            // Only the one for another app's export, which can still bring budgets and rules
            await Assert.That(cut.FindComponents<InputFile>()).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Import_FileChosen_ShowsWhatItHoldsForTheFirstAccount()
    {
        // Arrange
        _importsService.PreviewImportAsync(CurrentId, "statement.csv", Arg.Any<Stream>(), null,
                Arg.Any<CancellationToken>())
            .Returns(new ImportPreview { Format = ImportFormat.Csv, ColumnNames = ["Date"] });

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        // The page waits on the dialog, so the file's chosen alongside and the dialog closed once seen
        Task choosing = Task.Run(() =>
            cut.FindComponents<InputFile>()[^1].UploadFiles(InputFileContent.CreateFromText("Date\n", "statement.csv")));

        // Assert
        dialogs.WaitForState(() => dialogs.Markup.Contains("Import into Current", StringComparison.Ordinal));
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Close").ClickAsync(new());
        await choosing.WaitAsync(TestTimeouts.Wait);

        await _importsService.Received(1).PreviewImportAsync(CurrentId, "statement.csv", Arg.Any<Stream>(), null,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Import_FileTooBig_SaysSoWithoutSendingIt()
    {
        // Arrange
        IRenderedComponent<YourDataPage> cut = RenderPage();
        Render<MudSnackbarProvider>();

        // Act
        cut.FindComponents<InputFile>()[^1].UploadFiles(
            InputFileContent.CreateFromBinary(new byte[FileUploads.MaxSize + 1], "huge.csv"));

        // Assert
        await _importsService.DidNotReceiveWithAnyArgs().PreviewImportAsync(default, null!, null!, null, default);
    }

    [Test]
    public async Task Imports_Undo_WarnsWhatGoesThenUndoesAndListsThemAgain()
    {
        // Arrange
        using CultureScope culture = new();
        PastImport past = new()
        {
            Id = Guid.NewGuid(),
            AccountId = CurrentId,
            AccountName = "Current",
            FileName = "statement.csv",
            ImportedAt = new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc),
            From = new DateOnly(2026, 10, 1),
            To = new DateOnly(2026, 10, 31),
            TransactionCount = 34,
            ChangedCount = 2
        };

        bool undone = false;
        _importsService.When(x => x.UndoImportAsync(past.Id, Arg.Any<CancellationToken>())).Do(_ => undone = true);
        _importsService.GetImportsAsync(Arg.Any<CancellationToken>()).Returns(_ => Imports(undone, past));
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Act
        Task undoing = Button(cut, "Undo").ClickAsync(new());
        dialogs.WaitForState(() => dialogs.Markup.Contains("Undo importing statement.csv?", StringComparison.Ordinal));
        string warning = dialogs.Markup;
        await RowMenu.ConfirmAsync(dialogs, "Undo import");
        await undoing.WaitAsync(TestTimeouts.Wait);
        cut.WaitForState(() => !cut.Markup.Contains("Your imports", StringComparison.Ordinal));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(warning).Contains("Its 34 transactions are deleted.");
            await Assert.That(warning).Contains("2 of them have notes, tags, splits or documents");
        }

        await _importsService.Received(1).UndoImportAsync(past.Id, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Imports_Listed_SayWhereWhatAndWhen()
    {
        // Arrange
        using CultureScope culture = new();

        _importsService.GetImportsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new PastImport
            {
                Id = Guid.NewGuid(),
                AccountId = CurrentId,
                AccountName = "Current",
                FileName = "statement.csv",
                ImportedAt = new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc),
                From = new DateOnly(2026, 10, 1),
                To = new DateOnly(2026, 10, 31),
                TransactionCount = 34
            }
        ]);

        // Act
        IRenderedComponent<YourDataPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup)
            .Contains("Current · 34 transactions, 1 Oct 2026 to 31 Oct 2026 · imported 3 Nov 2026");
    }

    private static List<PastImport> Imports(bool undone, PastImport past)
    {
        if (undone)
        {
            return [];
        }

        return [past];
    }

    private IRenderedComponent<YourDataPage> RenderPage() =>
        Render<YourDataPage>(p => p.AddCascadingValue(_applicationState));

    private static Task ProtectAsync(IRenderedComponent<YourDataPage> cut) =>
        TurnOnAsync(cut, "Protect with a password");

    private static Task TurnOnAsync(IRenderedComponent<YourDataPage> cut, string label) =>
        cut.FindAll(".mud-switch").Single(x => x.TextContent.Trim() == label).QuerySelector("input")!
            .ChangeAsync(new() { Value = true });

    private static IElement Field(IRenderedComponent<YourDataPage> cut, string label)
    {
        string id = cut.FindAll("label").Single(x => x.TextContent.Trim() == label).GetAttribute("for")!;

        return cut.Find($"#{id}");
    }

    private static IElement DownloadButton(IRenderedComponent<YourDataPage> cut) =>
        Button(cut, "Download backup");

    private static IElement Button(IRenderedComponent<YourDataPage> cut, string text) =>
        cut.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
