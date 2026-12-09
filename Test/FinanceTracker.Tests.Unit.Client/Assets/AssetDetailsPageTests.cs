using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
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

    private IRenderedComponent<AssetDetailsPage> RenderPage() =>
        Render<AssetDetailsPage>(p => p
            .Add(x => x.Id, _home.Id)
            .AddCascadingValue(_applicationState));
}
