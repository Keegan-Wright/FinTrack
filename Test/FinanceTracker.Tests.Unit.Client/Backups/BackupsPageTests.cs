using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Pages.Admin;
using FinanceTracker.Contracts.Automation;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.Backups;

public class BackupsPageTests : ComponentTestBase
{
    private const string Password = "a long placeholder passphrase";

    private readonly IBackupService _backupService = Substitute.For<IBackupService>();
    private readonly ISyncNotifications _syncNotifications = Substitute.For<ISyncNotifications>();
    private readonly ApplicationState _applicationState = new();
    private Func<string, Task>? _onJobChanged;

    public BackupsPageTests()
    {
        AddBunitPersistentComponentState();
        AddAuthorization().SetAuthorized("admin").SetRoles("Admin");
        Services.AddSingleton(_backupService);
        Services.AddSingleton(_syncNotifications);

        _syncNotifications.SubscribeToJobsAsync(Arg.Any<Func<string, Task>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _onJobChanged = call.Arg<Func<string, Task>>();
                return Substitute.For<IDisposable>();
            });

        Services.AddScoped<IValidator<SaveBackupSettings>, SaveBackupSettingsValidator>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Render_Off_OnlySaysHowToTurnThemOn()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(new BackupStatus { IsEnabled = false });

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Scheduled backups are off", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("BACKUP_PATH");
            await Assert.That(cut.FindAll("button")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_NoPassword_AsksForOneAndCantBackUp()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status() with { HasPassword = false });

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".mud-alert").Count == 1);

        using (Assert.Multiple())
        {
            await Assert.That(cut.Find(".mud-alert").TextContent).Contains("won't run until a password is saved");
            await Assert.That(Button(cut, "Back up now").HasAttribute("disabled")).IsTrue();
            await Assert.That(Labels(cut)).Contains("Password");
        }
    }

    [Test]
    public async Task Render_SettingsRejected_SaysToSaveThePasswordAgain()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>())
            .Returns(Status() with { SettingsRejected = true });

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".mud-alert").Count == 1);

        using (Assert.Multiple())
        {
            await Assert.That(cut.Find(".mud-alert").TextContent).Contains("changed outside FinTrack");
            await Assert.That(Button(cut, "Back up now").HasAttribute("disabled")).IsTrue();
        }
    }

    [Test]
    public async Task Render_WithBackups_ListsThemNewestFirst()
    {
        // Arrange
        BackupStatus status = Status() with
        {
            Backups =
            [
                new BackupFile("fintrack-backup-20261211-030000.zip", new DateTime(2026, 12, 11, 3, 0, 0), 2048),
                new BackupFile("fintrack-backup-20261210-030000.zip", new DateTime(2026, 12, 10, 3, 0, 0), 1024)
            ]
        };

        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(status);

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-backups__name").Count == 2);

        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll(".ft-backups__name").Select(static x => x.TextContent.Trim()))
                .IsEquivalentTo(["fintrack-backup-20261211-030000.zip", "fintrack-backup-20261210-030000.zip"]);

            await Assert.That(cut.Markup).Contains("2 of up to 7 kept");
        }
    }

    [Test]
    public async Task Render_Enabled_LeavesWhenTheyRunToTheAutomationPage()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Next backup Saturday 12 Dec 03:00", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await Assert.That(Labels(cut)).DoesNotContain("How often");
            await Assert.That(Labels(cut)).DoesNotContain("Time (UTC)");
            await Assert.That(cut.FindAll("a").Select(static x => x.GetAttribute("href"))).Contains("Automation");
        }
    }

    [Test]
    public async Task Render_Paused_SaysSo()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status() with
        {
            IsScheduled = false, NextRun = null
        });

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() =>
            cut.Markup.Contains("Paused, so backups only run when asked to", StringComparison.Ordinal));

        await Assert.That(cut.Markup).DoesNotContain("Next backup");
    }

    [Test]
    public async Task Save_KeepChanged_SavesWithoutAPassword()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());
        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll("button").Count > 0);

        // Act
        await Field(cut, "Backups to keep").ChangeAsync(new() { Value = "14" });
        await cut.InvokeAsync(() => Button(cut, "Save").Click());

        // Assert
        await _backupService.Received(1).SaveSettingsAsync(
            Arg.Is<SaveBackupSettings>(x => x.Keep == 14 && x.Password == null),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Save_FirstTimeWithoutAPassword_AsksForOne()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status() with { HasPassword = false });
        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll("button").Count > 0);

        // Act
        await cut.InvokeAsync(() => Button(cut, "Save").Click());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Enter a password", StringComparison.Ordinal));

        await _backupService.DidNotReceive()
            .SaveSettingsAsync(Arg.Any<SaveBackupSettings>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Save_WithAPassword_SavesItAndReloads()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>())
            .Returns(Status() with { HasPassword = false }, Status());

        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll("button").Count > 0);

        // Act
        await Field(cut, "Password").ChangeAsync(new() { Value = Password });
        await Field(cut, "Confirm password").ChangeAsync(new() { Value = Password });
        await cut.InvokeAsync(() => Button(cut, "Save").Click());

        // Assert
        cut.WaitForState(() => cut.FindAll(".mud-alert").Count == 0);

        using (Assert.Multiple())
        {
            await _backupService.Received(1).SaveSettingsAsync(
                Arg.Is<SaveBackupSettings>(x => x.Password == Password && x.ConfirmPassword == Password),
                Arg.Any<CancellationToken>());

            await Assert.That(Labels(cut)).Contains("New password");
        }
    }

    [Test]
    public async Task BackUpNow_Confirmed_StartsOne()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll("button").Count > 0);

        // Act
        Task asking = Button(cut, "Back up now").ClickAsync(new());
        IElement confirm = dialogs.WaitForElement(".mud-dialog-actions button:last-child");
        await confirm.ClickAsync(new());
        await asking.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _backupService.Received(1).BackUpNowAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task BackUpNow_AlreadyRunning_SaysSo()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());

        _backupService.BackUpNowAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new JobAlreadyRunningException(BackupJobs.Backup));

        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll("button").Count > 0);

        // Act
        Task asking = Button(cut, "Back up now").ClickAsync(new());
        await dialogs.WaitForElement(".mud-dialog-actions button:last-child").ClickAsync(new());
        await asking.WaitAsync(TestTimeouts.Wait);

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("A backup is already running",
            StringComparison.Ordinal));
    }

    [Test]
    public async Task Render_NeverChecked_SaysSo()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-backups__check").Count == 1);
        await Assert.That(cut.Find(".ft-backups__check").TextContent).IsEqualTo("Not checked yet.");
    }

    [Test]
    public async Task Render_CheckPassed_SaysWhenAndWhichBackup()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status() with
        {
            LastChecked = new DateTime(2026, 12, 13, 5, 0, 0),
            LastCheckedBackup = "fintrack-backup-20261213-030000.zip",
            LastCheckPassed = true
        });

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-backups__check").Count == 1);

        using (Assert.Multiple())
        {
            await Assert.That(cut.Find(".ft-backups__check").TextContent)
                .IsEqualTo(
                    "Last checked 13 Dec 2026 05:00. fintrack-backup-20261213-030000.zip could be restored from.");

            await Assert.That(cut.FindAll(".mud-alert")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_Problem_ShowsWhatAndSince()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status() with
        {
            LastChecked = new DateTime(2026, 12, 13, 5, 0, 0),
            LastCheckedBackup = "fintrack-backup-20261213-030000.zip",
            Problem = "pg_restore couldn't read the dump.",
            FailingSince = new DateTime(2026, 12, 13, 5, 0, 0)
        });

        // Act
        IRenderedComponent<BackupsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".mud-alert").Count == 1);

        using (Assert.Multiple())
        {
            await Assert.That(cut.Find(".mud-alert").TextContent).Contains("since 13 Dec 2026 05:00");
            await Assert.That(cut.Find(".mud-alert").TextContent).Contains("pg_restore couldn't read the dump.");
            await Assert.That(cut.Find(".ft-backups__check").TextContent).EndsWith("It didn't pass.");
        }
    }

    [Test]
    public async Task CheckNow_StartsOne()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll("button").Count > 0);

        // Act
        await cut.InvokeAsync(() => Button(cut, "Check now").Click());

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("Check started", StringComparison.Ordinal));
        await _backupService.Received(1).CheckNowAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task JobChanged_CheckFinished_ShowsWhatItFound()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status(), Status() with
        {
            LastChecked = new DateTime(2026, 12, 13, 5, 0, 0),
            LastCheckedBackup = "fintrack-backup-20261213-030000.zip",
            LastCheckPassed = true
        });

        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => _onJobChanged is not null);

        // Act
        await cut.InvokeAsync(() => _onJobChanged!(BackupJobs.Check));

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("fintrack-backup-20261213-030000.zip could be restored from",
            StringComparison.Ordinal));

        await _backupService.Received(2).GetStatusAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task JobChanged_BackupFinished_ListsIt()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status(), Status() with
        {
            Backups = [new BackupFile("fintrack-backup-20261213-030000.zip", new DateTime(2026, 12, 13, 3, 0, 0), 2048)]
        });

        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => _onJobChanged is not null);

        // Act
        await cut.InvokeAsync(() => _onJobChanged!(BackupJobs.Backup));

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-backups__name").Count == 1);

        await Assert.That(cut.Find(".ft-backups__name").TextContent.Trim())
            .IsEqualTo("fintrack-backup-20261213-030000.zip");
    }

    [Test]
    public async Task JobChanged_AnotherJob_LeavesThePageAlone()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());
        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => _onJobChanged is not null);

        // Act
        await cut.InvokeAsync(() => _onJobChanged!("SyncAllUsersAsync"));

        // Assert
        await _backupService.Received(1).GetStatusAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task JobChanged_WhileTyping_KeepsWhatsTyped()
    {
        // Arrange
        _backupService.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(Status());
        IRenderedComponent<BackupsPage> cut = RenderPage();
        cut.WaitForState(() => _onJobChanged is not null);
        await Field(cut, "Backups to keep").ChangeAsync(new() { Value = "14" });

        // Act
        await cut.InvokeAsync(() => _onJobChanged!(BackupJobs.Backup));

        // Assert
        await Assert.That(Field(cut, "Backups to keep").GetAttribute("value")).IsEqualTo("14");
    }

    private static BackupStatus Status() => new()
    {
        IsEnabled = true,
        HasPassword = true,
        Keep = 7,
        IsScheduled = true,
        NextRun = new DateTime(2026, 12, 12, 3, 0, 0),
        Backups = []
    };

    private IRenderedComponent<BackupsPage> RenderPage() =>
        Render<BackupsPage>(p => p.AddCascadingValue(_applicationState));

    private static IEnumerable<string> Labels(IRenderedComponent<BackupsPage> cut) =>
        cut.FindAll("label").Select(static x => x.TextContent.Trim());

    private static IElement Field(IRenderedComponent<BackupsPage> cut, string label)
    {
        string id = cut.FindAll("label").Single(x => x.TextContent.Trim() == label).GetAttribute("for")!;

        return cut.Find($"#{id}");
    }

    private static IElement Button(IRenderedComponent<BackupsPage> cut, string text) =>
        cut.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
