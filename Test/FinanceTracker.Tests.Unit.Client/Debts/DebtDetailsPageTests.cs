using AngleSharp.Dom;
using Bunit;
using DebtDetailsPage = FinanceTracker.Client.Pages.DebtDetails;
using FinanceTracker.Client.Common;
using FinanceTracker.Client;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute.ExceptionExtensions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Debts;

public class DebtDetailsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly IAssetsService _assetsService = Substitute.For<IAssetsService>();
    private readonly ApplicationState _applicationState = new();

    private readonly Debt _debt = DebtTextTests.Debt(lender: "Car Finance Co", rate: 6.9m,
        forecast: DebtTextTests.Paying(4, new DateOnly(2027, 3, 2), interest: 20m));

    public DebtDetailsPageTests()
    {
        AddBunitPersistentComponentState();
        ITransactionsService transactionsService = Substitute.For<ITransactionsService>();
        transactionsService.GetAccountsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionAccountFilter>());

        Services.AddSingleton(_debtsService);
        _assetsService.GetAssetsAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<FinanceTracker.Contracts.Assets.Asset>());
        Services.AddSingleton(_assetsService);
        Services.AddSingleton(transactionsService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
    }

    [Test]
    public async Task Render_Debt_ShowsWhatsOwedItsTermsAndPayments()
    {
        // Arrange
        using CultureScope culture = new();
        Detail(new DebtPaymentItem
        {
            TransactionId = Guid.NewGuid(), Description = "CAR FINANCE", AccountName = "Current", Amount = 100m,
            PaidAt = new DateTime(2026, 10, 12, 12, 0, 0, DateTimeKind.Local), DecidedBy = TransferDecidedBy.Rule,
            RuleName = "Car finance"
        });

        // Act
        IRenderedComponent<DebtDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Car Finance Co · 6.9% APR · £250.00 a month");
            await Assert.That(cut.Markup).Contains("£900.00 left of £1,000.00");
            await Assert.That(cut.Markup).Contains("Paid off by Mar 2027, 4 more payments");
            await Assert.That(cut.Markup).Contains("£20.00 interest still to pay");
            await Assert.That(cut.Markup).Contains("CAR FINANCE");
            await Assert.That(cut.Markup).Contains("12 Oct 2026 · Current · By your rule Car finance");
        }
    }

    [Test]
    public async Task Render_NoPayments_SaysHowToLinkThem()
    {
        // Arrange
        Detail();

        // Act
        IRenderedComponent<DebtDetailsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.FindAll("a[href='Rules/new']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Render_NotTheirs_SaysItsGone()
    {
        // Arrange
        _debtsService.GetDebtAsync(_debt.Id, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException());

        // Act
        IRenderedComponent<DebtDetailsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("That debt doesn't exist any more");
    }

    [Test]
    public async Task WorkItOut_PayingMore_ComparesWithTheForecast()
    {
        // Arrange
        using CultureScope culture = new();
        Detail();
        _debtsService.ForecastAsync(_debt.Id, 300m, 0m, Arg.Any<CancellationToken>())
            .Returns(DebtTextTests.Paying(3, new DateOnly(2027, 2, 2), interest: 12m));
        IRenderedComponent<DebtDetailsPage> cut = RenderPage();

        // Act
        await cut.FindAll("button").Single(x => x.TextContent.Trim() == "Work it out").ClickAsync(new());

        // Assert
        await Assert.That(cut.Markup)
            .Contains("At £300.00 a month it's paid off by Feb 2027, 1 month sooner, saving £8.00 interest");
    }

    [Test]
    public async Task WorkItOut_WithALumpSum_SendsItAndSaysSo()
    {
        // Arrange
        using CultureScope culture = new();
        Detail();
        _debtsService.ForecastAsync(_debt.Id, 300m, 500m, Arg.Any<CancellationToken>())
            .Returns(DebtTextTests.Paying(2, new DateOnly(2027, 1, 2)));
        IRenderedComponent<DebtDetailsPage> cut = RenderPage();
        await cut.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == "And once now")
            .QuerySelector("input")!
            .ChangeAsync(new ChangeEventArgs { Value = "500" });

        // Act
        await cut.FindAll("button").Single(x => x.TextContent.Trim() == "Work it out").ClickAsync(new());

        // Assert
        await Assert.That(cut.Markup)
            .Contains("With £500.00 now and £300.00 a month it's paid off by Jan 2027, 2 months sooner");
    }

    [Test]
    public async Task Render_Mortgage_ShowsItsLoanToValueAndTheNextBand_AndWarnsItsDealEndsSoon()
    {
        // Arrange
        using CultureScope culture = new();
        Debt mortgage = DebtTextTests.Mortgage(new DateOnly(2027, 1, 31), DebtTextTests.Ltv(76.4m, 75, 3_500m));

        // Act
        IRenderedComponent<DebtDetailsPage> cut = RenderMortgage(mortgage);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Deal ends 31 Jan 2027");
            await Assert.That(cut.Markup).Contains("Its deal ends soon");
            await Assert.That(cut.Markup).Contains("76.4% of Home's £250,000.00");
            await Assert.That(cut.Markup)
                .Contains("Pay off £3,500.00 more to reach 75%, which can mean a better rate");
        }
    }

    [Test]
    public async Task Render_MortgageOnNoProperty_SaysToChooseOne()
    {
        // Act
        IRenderedComponent<DebtDetailsPage> cut = RenderMortgage(DebtTextTests.Mortgage(null, null));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("No deal end given");
            await Assert.That(cut.Markup).Contains("Say which property it's on to see your loan to value");
            await Assert.That(cut.Markup).DoesNotContain("Its deal ends soon");
        }
    }

    [Test]
    public async Task Render_MortgageOnAPropertyNotSharedWithThem_SaysSo()
    {
        // Act
        IRenderedComponent<DebtDetailsPage> cut =
            RenderMortgage(DebtTextTests.Mortgage(null, null, propertyId: Guid.NewGuid()));

        // Assert
        await Assert.That(cut.Markup).Contains("which isn't shared with you");
    }

    [Test]
    public async Task Synced_ShowsTheNewPayments()
    {
        // Arrange
        using CultureScope culture = new();
        Detail();
        IRenderedComponent<DebtDetailsPage> cut = RenderPage();
        Detail(new DebtPaymentItem
        {
            TransactionId = Guid.NewGuid(), Description = "CAR FINANCE", AccountName = "Current", Amount = 100m,
            PaidAt = new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Local), DecidedBy = TransferDecidedBy.Rule,
            RuleName = "Car finance"
        });

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        await Assert.That(cut.Markup).Contains("2 Nov 2026 · Current · By your rule Car finance");
    }

    private void Detail(params DebtPaymentItem[] payments) =>
        _debtsService.GetDebtAsync(_debt.Id, Arg.Any<CancellationToken>()).Returns(new DebtDetail
        {
            Debt = _debt,
            Payments = payments,
            History =
            [
                new DebtBalancePoint { On = new DateOnly(2026, 1, 1), Owed = 1000m },
                new DebtBalancePoint { On = new DateOnly(2026, 11, 2), Owed = 900m }
            ]
        });

    private IRenderedComponent<DebtDetailsPage> RenderMortgage(Debt mortgage)
    {
        _debtsService.GetDebtAsync(mortgage.Id, Arg.Any<CancellationToken>())
            .Returns(new DebtDetail { Debt = mortgage });
        return Render<DebtDetailsPage>(p => p
            .Add(x => x.Id, mortgage.Id)
            .AddCascadingValue(_applicationState));
    }

    private IRenderedComponent<DebtDetailsPage> RenderPage() =>
        Render<DebtDetailsPage>(p => p
            .Add(x => x.Id, _debt.Id)
            .AddCascadingValue(_applicationState));
}
