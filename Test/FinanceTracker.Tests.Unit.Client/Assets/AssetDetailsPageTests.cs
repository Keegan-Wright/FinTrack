using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using AssetDetailsPage = FinanceTracker.Client.Pages.AssetDetails;

namespace FinanceTracker.Tests.Unit.Client.Assets;

public class AssetDetailsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly IAssetsService _assetsService = Substitute.For<IAssetsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly ApplicationState _applicationState = new();

    private readonly Asset _home = new()
    {
        Id = Guid.NewGuid(),
        Name = "Home",
        Kind = AssetKind.Property,
        Value = 262_500m,
        ValuedOn = new DateOnly(2026, 10, 1),
        RemindEveryMonths = 3,
        UpdateDueOn = new DateOnly(2027, 1, 1),
        Values =
        [
            new AssetValue { On = new DateOnly(2026, 4, 1), Value = 250_000m },
            new AssetValue { On = new DateOnly(2026, 10, 1), Value = 262_500m }
        ]
    };

    public AssetDetailsPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_assetsService);
        IRenewalsService renewals = Substitute.For<IRenewalsService>();
        renewals.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddSingleton(renewals);
        Services.AddSingleton(Substitute.For<IBillsService>());
        Services.AddSingleton(_debtsService);
        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
    }

    [Test]
    public async Task Render_Asset_ShowsItsValueChangeAndEachValueLatestFirst()
    {
        // Arrange
        using CultureScope culture = new();
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(_home);

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Property · valued 1 Oct 2026");
            await Assert.That(cut.Markup).Contains("+£12,500.00 since 1 Apr 2026");
            await Assert.That(cut.Markup).Contains("Reminded every 3 months, next on 1 Jan 2027");
            await Assert.That(cut.Markup.IndexOf("1 Oct 2026</p>", StringComparison.Ordinal))
                .IsLessThan(cut.Markup.IndexOf("1 Apr 2026</p>", StringComparison.Ordinal));
            await Assert.That(cut.FindAll("button[aria-label^='Remove the value from']")).Count().IsEqualTo(2);
        }
    }

    [Test]
    public async Task Render_WithPayments_ListsThemAndSaysTheValueIncludesThem()
    {
        // Arrange
        using CultureScope culture = new();
        Asset pension = new()
        {
            Id = _home.Id,
            Name = "Pension",
            Kind = AssetKind.Pension,
            Value = 40_900m,
            ValuedOn = new DateOnly(2026, 8, 2),
            Values = [new AssetValue { On = new DateOnly(2026, 8, 2), Value = 40_000m }],
            History =
            [
                new AssetValue { On = new DateOnly(2026, 8, 2), Value = 40_000m },
                new AssetValue { On = new DateOnly(2026, 9, 1), Value = 40_900m }
            ],
            Payments =
            [
                new AssetPaymentItem
                {
                    TransactionId = Guid.NewGuid(), Description = "PENSION CO", AccountName = "Current",
                    Amount = 900m, PaidAt = new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc),
                    DecidedBy = TransferDecidedBy.Rule, RuleName = "Pension top up"
                }
            ]
        };
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(pension);

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Valued 2 Aug 2026, with payments since");
            await Assert.That(cut.Markup).Contains("PENSION CO");
            await Assert.That(cut.Markup).Contains("1 Sept 2026 · Current · By rule Pension top up");
        }
    }

    [Test]
    public async Task Render_WithPaydayPayments_ListsThem()
    {
        // Arrange
        using CultureScope culture = new();
        Asset pension = new()
        {
            Id = _home.Id, Name = "Pension", Kind = AssetKind.Pension, Value = 40_200m,
            ValuedOn = new DateOnly(2026, 8, 2),
            Values = [new AssetValue { On = new DateOnly(2026, 8, 2), Value = 40_000m }],
            PaydayPayments =
                [new AssetPaydayItem { Name = "Pension top-up", Amount = 200m, On = new DateOnly(2026, 9, 1) }]
        };
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(pension);

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Pension top-up");
            await Assert.That(cut.Markup).Contains("1 Sept 2026 · From your payday");
            await Assert.That(cut.Markup).DoesNotContain("None yet");
        }
    }

    [Test]
    public async Task Render_PropertyWithAMortgage_ShowsTheEquityLeft()
    {
        // Arrange, one mortgage on it, one on another property and a loan
        using CultureScope culture = new();
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(_home);
        Debt mortgage = Debt("Mortgage", 180_000m, isMortgage: true, _home.Id);
        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            mortgage, Debt("Flat mortgage", 90_000m, isMortgage: true, Guid.NewGuid()),
            Debt("Car loan", 8_000m, isMortgage: false, null)
        }.ToAsyncEnumerable());

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Equity");
            await Assert.That(cut.Markup).Contains("£82,500.00");
            await Assert.That(cut.Markup).Contains("After £180,000.00 owed on Mortgage");
            await Assert.That(cut.Find($"a[href='Debts/{mortgage.Id}']").TextContent.Trim()).IsEqualTo("Mortgage");
            await Assert.That(cut.Markup).DoesNotContain("Flat mortgage");
        }
    }

    [Test]
    public async Task Render_PropertyWithNoMortgage_HasNoEquity()
    {
        // Arrange
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(_home);

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("Equity");
    }

    [Test]
    public async Task Render_Gone_SaysSo()
    {
        // Arrange
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).ThrowsAsync(new NotFoundException());

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("That asset doesn't exist any more");
    }

    [Test]
    public async Task RemoveValue_Confirmed_TakesItOutAndShowsTheAssetAsItIsNow()
    {
        // Arrange
        using CultureScope culture = new();
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(_home);
        Asset afterwards = new()
        {
            Id = _home.Id, Name = "Home", Kind = AssetKind.Property, Value = 250_000m,
            ValuedOn = new DateOnly(2026, 4, 1), Values = [_home.Values[0]]
        };
        _assetsService.RemoveValueAsync(_home.Id, new DateOnly(2026, 10, 1), Arg.Any<CancellationToken>())
            .Returns(afterwards);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();
        Task removing = cut.Find("button[aria-label='Remove the value from 1 Oct 2026']").ClickAsync(new());

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Remove");
        await removing.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("button[aria-label^='Remove the value from']")).IsEmpty();
            await Assert.That(cut.Markup).Contains("First value");
        }
    }

    [Test]
    public async Task Render_WithRunningCosts_ShowsTheirTotalsMonthsAndPayments()
    {
        // Arrange
        using CultureScope culture = new();
        Asset car = new()
        {
            Id = _home.Id,
            Name = "Car",
            Kind = AssetKind.Vehicle,
            Value = 7_000m,
            ValuedOn = new DateOnly(2026, 6, 1),
            Values = [new AssetValue { On = new DateOnly(2026, 6, 1), Value = 7_000m }],
            RunningCosts = new AssetRunningCosts
            {
                From = new DateOnly(2025, 11, 1),
                To = new DateOnly(2026, 10, 31),
                Total = 95m,
                MonthlyAverage = 7.92m,
                Since = new DateOnly(2025, 5, 1),
                SinceTotal = 395m,
                ValueChange = -1_000m,
                Months =
                [
                    new AssetCostMonth
                    {
                        Month = new DateOnly(2026, 9, 1),
                        Total = 95m,
                        Tags =
                        [
                            new AssetCostTag { Tag = "Fuel", Amount = 60m },
                            new AssetCostTag { Tag = "Insurance", Amount = 35m }
                        ]
                    }
                ],
                Payments =
                [
                    new AssetCostItem
                    {
                        TransactionId = Guid.NewGuid(), Description = "INSURE CO", AccountName = "Current",
                        Amount = 35m, PaidAt = new DateTime(2026, 9, 5, 12, 0, 0, DateTimeKind.Utc),
                        DecidedBy = TransferDecidedBy.User, BillName = "Insurance"
                    }
                ]
            }
        };
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(car);

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£7.92 a month");
            await Assert.That(cut.Markup).Contains("Since 1 May 2025");
            await Assert.That(cut.Markup).Contains("Value down");
            await Assert.That(cut.Markup).Contains("Fuel £60.00 · Insurance £35.00");
            await Assert.That(cut.Markup).Contains("5 Sept 2026 · Current · Pays Insurance");
            await Assert.That(cut.Markup).DoesNotContain("Mortgage payments aren't counted");
        }
    }

    [Test]
    public async Task Render_HomeWithRunningCosts_SaysMortgagePaymentsArentCounted()
    {
        // Arrange
        Asset home = new()
        {
            Id = _home.Id,
            Name = _home.Name,
            Kind = AssetKind.Property,
            Value = _home.Value,
            ValuedOn = _home.ValuedOn,
            Values = _home.Values,
            RunningCosts = new AssetRunningCosts { Total = 1_200m, SinceTotal = 1_200m }
        };
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(home);

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("Mortgage payments aren't counted");
    }

    [Test]
    public async Task ShowAllPayments_ManyRunningCosts_ListsTheRestAfterTheLatestTen()
    {
        // Arrange
        List<AssetCostItem> payments = Enumerable.Range(1, 12)
            .Select(static day => new AssetCostItem
            {
                TransactionId = Guid.NewGuid(), Description = $"FUEL {day}", AccountName = "Current",
                Amount = 50m, PaidAt = new DateTime(2026, 10, 13 - day, 12, 0, 0, DateTimeKind.Utc),
                DecidedBy = TransferDecidedBy.User
            })
            .ToList();
        Asset car = new()
        {
            Id = _home.Id,
            Name = "Car",
            Kind = AssetKind.Vehicle,
            Value = 7_000m,
            ValuedOn = new DateOnly(2026, 6, 1),
            Values = [new AssetValue { On = new DateOnly(2026, 6, 1), Value = 7_000m }],
            RunningCosts = new AssetRunningCosts { Total = 600m, SinceTotal = 600m, Payments = payments }
        };
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(car);
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();
        bool hidBeforeShowing = !cut.Markup.Contains("FUEL 11") && cut.Markup.Contains("FUEL 10");

        // Act
        cut.FindAll("button").Single(x => x.TextContent.Contains("Show all 12 payments")).Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(hidBeforeShowing).IsTrue();
            await Assert.That(cut.Markup).Contains("FUEL 12");
            await Assert.That(cut.Markup).Contains("Show fewer");
        }
    }

    [Test]
    public async Task Render_NoRunningCosts_SaysHowToAddThem()
    {
        // Arrange
        _assetsService.GetAssetAsync(_home.Id, Arg.Any<CancellationToken>()).Returns(_home);

        // Act
        IRenderedComponent<AssetDetailsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("Mark a transaction as a running cost");
    }

    private static Debt Debt(string name, decimal owed, bool isMortgage, Guid? propertyId) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Owed = owed,
        MonthlyPayment = 900m,
        StartingBalance = owed,
        Forecast = new DebtForecast(),
        IsMortgage = isMortgage,
        PropertyId = propertyId
    };

    private IRenderedComponent<AssetDetailsPage> RenderPage() =>
        Render<AssetDetailsPage>(p => p
            .Add(x => x.Id, _home.Id)
            .AddCascadingValue(_applicationState));
}
