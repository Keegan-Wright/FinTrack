using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.EmergencyPacks;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.EmergencyPacks;

/// <summary>
/// The people to contact and free text the user adds to their pack on Your data.
/// </summary>
public class EmergencyPackSectionTests : ComponentTestBase
{
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly ApplicationState _applicationState = new();
    private EmergencyPack? _changed;

    public EmergencyPackSectionTests()
    {
        Services.AddSingleton(_exportsService);
        Services.AddScoped<IValidator<SaveEmergencyPack>, SaveEmergencyPackValidator>();
        Services.AddScoped<IValidator<PackContact>, PackContactValidator>();
        Services.AddScoped<IValidator<ExportEmergencyPack>, ExportEmergencyPackValidator>();

        Services.AddSingleton<TimeProvider>(
            new FixedTimeProvider(new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc)));

        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        _exportsService.SaveEmergencyPackAsync(Arg.Any<SaveEmergencyPack>(), Arg.Any<CancellationToken>())
            .Returns(x => new EmergencyPack
            {
                Notes = x.Arg<SaveEmergencyPack>().Notes,
                Contacts = x.Arg<SaveEmergencyPack>().Contacts
            });
    }

    [Test]
    public async Task Render_NoOneYet_SaysWhoToAdd()
    {
        // Act
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(new EmergencyPack());

        // Assert
        await Assert.That(cut.Markup).Contains("No one yet. Add your solicitor, executor or employer.");
    }

    [Test]
    public async Task Render_ListsEachPersonWithTheirDetails()
    {
        // Arrange
        EmergencyPack pack = new()
        {
            Contacts = [new PackContact { Name = "Jane Doe", Role = "Solicitor", Phone = "01234 567890" }]
        };

        // Act
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(pack);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Jane Doe");
            await Assert.That(cut.Markup).Contains("Solicitor · 01234 567890");
        }
    }

    [Test]
    public async Task AddSomeone_SavesThemAfterTheOthers()
    {
        // Arrange
        EmergencyPack pack = new() { Notes = "Kept", Contacts = [new PackContact { Name = "Jane Doe" }] };
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(pack);
        Task adding = Button(cut, "Add someone").ClickAsync(new());
        Field(dialogs, "Name").Input("Sam Smith");
        Field(dialogs, "Who they are").Change("Executor");

        // Act
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").ClickAsync(new());
        await adding.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await _exportsService.Received(1).SaveEmergencyPackAsync(
                Arg.Is<SaveEmergencyPack>(x => x.Notes == "Kept" &&
                                               x.Contacts.Select(c => c.Name).SequenceEqual(new[]
                                                   { "Jane Doe", "Sam Smith" }) &&
                                               x.Contacts[1].Role == "Executor"),
                Arg.Any<CancellationToken>());

            await Assert.That(_changed?.Contacts.Count).IsEqualTo(2);
        }
    }

    [Test]
    public async Task AddSomeone_WithoutAName_StaysOpenAndSavesNothing()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(new EmergencyPack());
        Task adding = Button(cut, "Add someone").ClickAsync(new());
        Field(dialogs, "Who they are").Change("Executor");

        // Act
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").ClickAsync(new());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(adding.IsCompleted).IsFalse();

            await _exportsService.DidNotReceive().SaveEmergencyPackAsync(Arg.Any<SaveEmergencyPack>(),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Delete_TakesThemOffOnceConfirmed()
    {
        // Arrange
        EmergencyPack pack = new()
        {
            Contacts = [new PackContact { Name = "Jane Doe" }, new PackContact { Name = "Sam Smith" }]
        };

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(pack);
        Task deleting = await RowMenu.StartAsync(cut, popovers, "Jane Doe", "Delete");

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await deleting.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _exportsService.Received(1).SaveEmergencyPackAsync(
            Arg.Is<SaveEmergencyPack>(x => x.Contacts.Count == 1 && x.Contacts[0].Name == "Sam Smith"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SaveNotes_SavesThemWithTheContacts()
    {
        // Arrange
        EmergencyPack pack = new() { Contacts = [new PackContact { Name = "Jane Doe" }] };
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(pack);
        await Assert.That(Button(cut, "Save").HasAttribute("disabled")).IsTrue();
        cut.Find("textarea").Change("The will is with the solicitor");

        // Act
        await Button(cut, "Save").ClickAsync(new());

        // Assert
        await _exportsService.Received(1).SaveEmergencyPackAsync(
            Arg.Is<SaveEmergencyPack>(x => x.Notes == "The will is with the solicitor" && x.Contacts.Count == 1),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_NotMadeYet_SaysSo_AndAsksForAPassword()
    {
        // Act
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(new EmergencyPack());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Not made yet.");
            await Assert.That(cut.FindAll("input[type='password']")).Count().IsEqualTo(2);
        }
    }

    [Test]
    public async Task Render_Made_SaysWhenAndWhenItsNextDue()
    {
        // Arrange
        EmergencyPack pack = new() { LastMadeOn = new DateOnly(2026, 6, 1), RemindOn = new DateOnly(2026, 12, 1) };

        // Act
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(pack);

        // Assert
        await Assert.That(cut.Markup).Contains("Last made on 1 Jun 2026");
    }

    [Test]
    public async Task Download_PasswordsDontMatch_MakesNothing()
    {
        // Arrange
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(new EmergencyPack());
        PasswordField(cut, "Password").Change("Placeholder pack password");
        PasswordField(cut, "Confirm password").Change("Placeholder other password");

        // Act
        await Button(cut, "Download pack").ClickAsync(new());

        // Assert
        await _exportsService.DidNotReceive().WriteEmergencyPackAsync(Arg.Any<ExportEmergencyPack>(),
            Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Download_WithAPassword_SavesTheZipAndShowsItWasMade()
    {
        // Arrange
        const string password = "Placeholder pack password";

        _exportsService.GetEmergencyPackAsync(Arg.Any<CancellationToken>()).Returns(new EmergencyPack
        {
            LastMadeOn = new DateOnly(2026, 12, 21), RemindOn = new DateOnly(2027, 6, 21)
        });

        IRenderedComponent<EmergencyPackSection> cut = RenderSection(new EmergencyPack());
        PasswordField(cut, "Password").Change(password);
        PasswordField(cut, "Confirm password").Change(password);

        // Act
        await Button(cut, "Download pack").ClickAsync(new());
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));

        // Assert
        JSRuntimeInvocation saved = JSInterop.Invocations.Single(static x => x.Identifier == "ftDownloadFile");

        using (Assert.Multiple())
        {
            await _exportsService.Received(1).WriteEmergencyPackAsync(
                Arg.Is<ExportEmergencyPack>(x => x.Password == password && x.ConfirmPassword == password),
                Arg.Any<Stream>(), Arg.Any<CancellationToken>());

            await Assert.That(saved.Arguments[0]).IsEqualTo("fintrack-pack-2026-12-21.zip");
            await Assert.That(_changed?.LastMadeOn).IsEqualTo(new DateOnly(2026, 12, 21));
        }
    }

    [Test]
    public async Task Download_PasswordTurnedOff_WarnsAndMakesAPlainZip()
    {
        // Arrange
        _exportsService.GetEmergencyPackAsync(Arg.Any<CancellationToken>()).Returns(new EmergencyPack());
        IRenderedComponent<EmergencyPackSection> cut = RenderSection(new EmergencyPack());

        await cut.FindAll(".mud-switch").Single(static x => x.TextContent.Trim() == "Protect with a password")
            .QuerySelector("input")!.ChangeAsync(new() { Value = false });

        // Act
        await Button(cut, "Download pack").ClickAsync(new());
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Without a password anyone who finds the file");

            await _exportsService.Received(1).WriteEmergencyPackAsync(
                Arg.Is<ExportEmergencyPack>(x => x.Password == null), Arg.Any<Stream>(),
                Arg.Any<CancellationToken>());
        }
    }

    private IRenderedComponent<EmergencyPackSection> RenderSection(EmergencyPack pack)
    {
        Render<MudSnackbarProvider>();

        return Render<EmergencyPackSection>(p => p
            .Add(x => x.Pack, pack)
            .Add(x => x.PackChanged, x => _changed = x)
            .AddCascadingValue(_applicationState));
    }

    private static IElement Button(IRenderedComponent<EmergencyPackSection> cut, string text) =>
        cut.FindAll("button").Single(x => x.TextContent.Trim() == text);

    private static IElement PasswordField(IRenderedComponent<EmergencyPackSection> cut, string label) =>
        cut.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private static IElement Field(IRenderedComponent<MudDialogProvider> dialogs, string label) =>
        dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;
}
