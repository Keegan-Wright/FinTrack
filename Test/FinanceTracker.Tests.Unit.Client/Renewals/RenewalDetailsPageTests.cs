using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RenewalDetailsPage = FinanceTracker.Client.Pages.RenewalDetails;

namespace FinanceTracker.Tests.Unit.Client.Renewals;

public class RenewalDetailsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 11, 2);

    private readonly IRenewalsService _renewalsService = Substitute.For<IRenewalsService>();
    private readonly ApplicationState _applicationState = new();
    private readonly Renewal _car = new()
    {
        Id = Guid.NewGuid(),
        Name = "Car insurance",
        Kind = RenewalKind.Insurance,
        Provider = "Example Insurer",
        Reference = "POL-0000",
        Notes = "Both drivers",
        RenewsOn = new DateOnly(2026, 11, 20),
        RenewEveryMonths = 12,
        RemindDaysBefore = 30,
        IsDueSoon = true,
        AssetId = Guid.NewGuid(),
        AssetName = "Car",
        DocumentCount = 2,
        History = [new PastRenewal { Due = new DateOnly(2025, 11, 20), RenewedOn = new DateOnly(2025, 11, 10) }]
    };

    public RenewalDetailsPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_renewalsService);
        Services.AddSingleton(Substitute.For<IBillsService>());
        Services.AddSingleton(Substitute.For<IAssetsService>());
        Services.AddSingleton(Substitute.For<IDocumentsService>());
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        _renewalsService.GetRenewalAsync(_car.Id, Arg.Any<CancellationToken>()).Returns(_car);
    }

    [Test]
    public async Task Render_ShowsItsDetailsDocumentsAndHistory()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<RenewalDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("due in 18 days");
            await Assert.That(cut.Markup).Contains("Every year · reminded 30 days before");
            await Assert.That(cut.Markup).Contains("POL-0000");
            await Assert.That(cut.Markup).Contains("Both drivers");
            await Assert.That(cut.Markup).Contains("2 documents");
            await Assert.That(cut.Markup).Contains("Due 20 Nov 2025");
            await Assert.That(cut.Markup).Contains("Renewed 10 Nov 2025");
            await Assert.That(cut.FindAll($"a[href='Assets/{_car.AssetId}']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_Gone_SaysSo()
    {
        // Arrange
        _renewalsService.GetRenewalAsync(_car.Id, Arg.Any<CancellationToken>())
            .ThrowsAsync(new NotFoundException("gone"));

        // Act
        IRenderedComponent<RenewalDetailsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("exist any more");
    }

    [Test]
    public async Task Render_SharedToSee_HasNoActions()
    {
        // Arrange
        Renewal shared = new()
        {
            Id = _car.Id, Name = "Home insurance", RenewsOn = new DateOnly(2027, 5, 1), RenewEveryMonths = 12,
            RemindDaysBefore = 30, SharedBy = "Jane Doe", CanChange = false
        };

        _renewalsService.GetRenewalAsync(_car.Id, Arg.Any<CancellationToken>()).Returns(shared);

        // Act
        IRenderedComponent<RenewalDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("you can see it");

            await Assert.That(cut.FindAll("button").Select(static x => x.TextContent.Trim()))
                .DoesNotContain("Renewed");

            await Assert.That(cut.Markup).Contains("Show documents");
        }
    }

    [Test]
    public async Task Renewed_SavesItAndShowsItMovedOn()
    {
        // Arrange
        Renewal moved = new()
        {
            Id = _car.Id, Name = "Car insurance", RenewsOn = new DateOnly(2027, 11, 20), RenewEveryMonths = 12,
            RemindDaysBefore = 30
        };

        _renewalsService.RenewAsync(_car.Id, Arg.Any<RenewRenewal>(), Arg.Any<CancellationToken>()).Returns(moved);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        IRenderedComponent<RenewalDetailsPage> cut = RenderPage();

        Task renewing = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Renewed")
            .ClickAsync(new());

        _renewalsService.GetRenewalAsync(_car.Id, Arg.Any<CancellationToken>()).Returns(moved);

        // Act
        await dialogs.WaitForElements(".mud-dialog button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new());

        await renewing.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await _renewalsService.Received(1).RenewAsync(_car.Id, Arg.Is<RenewRenewal>(x => x.RenewedOn == Today),
                Arg.Any<CancellationToken>());

            await Assert.That(cut.Markup).DoesNotContain("due in 18 days");
        }
    }

    private IRenderedComponent<RenewalDetailsPage> RenderPage() =>
        Render<RenewalDetailsPage>(p => p
            .Add(x => x.Id, _car.Id)
            .AddCascadingValue(_applicationState));
}
