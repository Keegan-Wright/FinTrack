using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using TaxYearPage = FinanceTracker.Client.Pages.TaxYear;

namespace FinanceTracker.Tests.Unit.Client.TaxYears;

public class TaxYearPageTests : ComponentTestBase
{
    private readonly ITaxYearService _taxYearService = Substitute.For<ITaxYearService>();
    private readonly ApplicationState _applicationState = new();

    public TaxYearPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddScoped<IValidator<ChangeTaxYearAllowances>, ChangeTaxYearAllowancesValidator>();
        Services.AddScoped<IValidator<ChangeIsaPaidElsewhere>, ChangeIsaPaidElsewhereValidator>();
        Services.AddSingleton(_taxYearService);
        _taxYearService.GetTaxYearAsync(null, Arg.Any<CancellationToken>()).Returns(TaxYearSummaries.Current());
        _taxYearService.GetTaxYearAsync(2025, Arg.Any<CancellationToken>()).Returns(TaxYearSummaries.Before());
    }

    [Test]
    public async Task Render_ShowsTheIsaAllowanceAndInterestAgainstTheirs()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<TaxYearPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("2026 to 2027");
            await Assert.That(cut.Markup).Contains("6 Apr 2026 – 5 Apr 2027");
            await Assert.That(cut.Markup).Contains("of £20,000.00");
            await Assert.That(cut.Markup).Contains("£5,000.00 left to pay in by 5 Apr 2027.");
            await Assert.That(cut.Markup).Contains("Cash ISA");
            await Assert.That(cut.Markup).Contains("£600.00 more can be earned before tax may be due.");
            await Assert.That(cut.Markup).Contains("Joint account, your half");
            await Assert.That(cut.Markup).Contains("FinTrack doesn't work out tax.");
        }
    }

    [Test]
    public async Task Render_TheCurrentYear_CantGoForward()
    {
        // Act
        IRenderedComponent<TaxYearPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Find("button[aria-label='Tax year after']").HasAttribute("disabled")).IsTrue();
    }

    [Test]
    public async Task TaxYearBefore_ShowsIt_WithNoIsasMarkedAndInterestOver()
    {
        // Arrange
        using CultureScope culture = new();
        IRenderedComponent<TaxYearPage> cut = RenderPage();

        // Act
        await cut.Find("button[aria-label='Tax year before']").ClickAsync(new MouseEventArgs());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("2025 to 2026");
            await Assert.That(cut.Markup).Contains("Mark your ISAs on Accounts, or on Assets");
            await Assert.That(cut.Markup).Contains("£200.00 over your allowance, so tax may be due on it.");
            await Assert.That(cut.Find("button[aria-label='Tax year after']").HasAttribute("disabled")).IsFalse();
        }
    }

    [Test]
    public async Task ChangeAllowances_SavesThem()
    {
        // Arrange
        _taxYearService.ChangeAllowancesAsync(Arg.Any<ChangeTaxYearAllowances>(), 2026, Arg.Any<CancellationToken>())
            .Returns(TaxYearSummaries.Current());
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<TaxYearPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button")
            .Single(static x => x.TextContent.Trim() == "Change allowances").Click());
        dialogs.WaitForElements(".mud-dialog input")[1].Input("500");
        // Found and pressed in one go, as the dialog renders again after the input
        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .Click());
        cut.WaitForState(() => _taxYearService.ReceivedCalls()
            .Any(static x => x.GetMethodInfo().Name == nameof(ITaxYearService.ChangeAllowancesAsync)));

        // Assert
        await _taxYearService.Received(1).ChangeAllowancesAsync(
            Arg.Is<ChangeTaxYearAllowances>(static x => x.IsaAllowance == 20_000m && x.SavingsAllowance == 500m),
            2026, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task PaidElsewhere_IntoAnIsaAsset_SavesIt()
    {
        // Arrange
        using CultureScope culture = new();
        TaxYearSummary year = TaxYearSummaries.Current();
        Guid sharesId = Guid.NewGuid();
        year.IsaAssets.Add(new TaxYearIsaAsset
            { AssetId = sharesId, Name = "Stocks ISA", Amount = 2_000m, PaidElsewhere = 0m });
        _taxYearService.GetTaxYearAsync(null, Arg.Any<CancellationToken>()).Returns(year);
        _taxYearService.ChangeIsaPaidElsewhereAsync(sharesId, Arg.Any<ChangeIsaPaidElsewhere>(), 2026,
            Arg.Any<CancellationToken>()).Returns(year);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<TaxYearPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.Find("button[aria-label='Paid into Stocks ISA elsewhere']").Click());
        dialogs.WaitForElement(".mud-dialog input").Input("1500");
        await dialogs.InvokeAsync(() => dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .Click());
        cut.WaitForState(() => _taxYearService.ReceivedCalls()
            .Any(static x => x.GetMethodInfo().Name == nameof(ITaxYearService.ChangeIsaPaidElsewhereAsync)));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("On Assets");
            await _taxYearService.Received(1).ChangeIsaPaidElsewhereAsync(sharesId,
                Arg.Is<ChangeIsaPaidElsewhere>(static x => x.Amount == 1_500m), 2026, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Synced_LoadsTheYearShownAgain()
    {
        // Arrange
        IRenderedComponent<TaxYearPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        await _taxYearService.Received(1).GetTaxYearAsync(2026, Arg.Any<CancellationToken>());
    }

    private IRenderedComponent<TaxYearPage> RenderPage() =>
        Render<TaxYearPage>(p => p.AddCascadingValue(_applicationState));
}
