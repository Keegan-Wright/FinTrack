using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Pages.Settings;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Connections;

public class ProviderSetupPageTests : ComponentTestBase
{
    private readonly IOpenBankingService _openBankingService = Substitute.For<IOpenBankingService>();
    private readonly ApplicationState _applicationState = new();

    public ProviderSetupPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_openBankingService);

        _openBankingService.GetOpenBankingProvidersForClientAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<OpenBankingProvider>());

        _openBankingService.GetConnectionsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<BankConnectionSummary>());

        _openBankingService.AddVendorViaAccessCodeAsync(Arg.Any<AddVendor>(), Arg.Any<CancellationToken>())
            .Returns(true);
    }

    [Test]
    public async Task Synced_ShowsAccessThatHasEnded()
    {
        // Arrange
        using CultureScope culture = new();
        ConsentState state = ConsentState.Active;

        _openBankingService.GetConnectionsAsync(Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            new BankConnectionSummary
            {
                ConnectionId = Guid.NewGuid(),
                Name = "Bank",
                Logo = [],
                ConsentExpiresAt = new DateTime(2099, 1, 31, 12, 0, 0, DateTimeKind.Local),
                ConsentState = state
            }
        }.ToAsyncEnumerable());

        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));
        state = ConsentState.Lapsed;

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Access ended 31 Jan 2099, renew to sync again");
            await Assert.That(_applicationState.ConnectionsToRenew).IsEqualTo(1);
        }
    }

    [Test]
    public async Task ComingBackWithTheSignInsState_ConnectsAndTakesTheCodeOutOfTheAddress()
    {
        // Arrange
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("ProviderSetup?code=bank-code&state=sign-in-state");

        // Act
        Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Assert
        using (Assert.Multiple())
        {
            await _openBankingService.Received(1).AddVendorViaAccessCodeAsync(
                Arg.Is<AddVendor>(x => x.AccessCode == "bank-code" && x.State == "sign-in-state"),
                Arg.Any<CancellationToken>());

            await Assert.That(navigation.Uri).DoesNotContain("code=");
        }

        // The banks to pick from only load once the code's used, a long list doesn't hold it up
        Received.InOrder(() =>
        {
            _openBankingService.AddVendorViaAccessCodeAsync(Arg.Any<AddVendor>(), Arg.Any<CancellationToken>());
            _openBankingService.GetOpenBankingProvidersForClientAsync(Arg.Any<CancellationToken>());
        });
    }

    [Test]
    public async Task ComingBackWithoutAState_FillsTheCodeInForTheUserToConfirm()
    {
        // Arrange
        Services.GetRequiredService<NavigationManager>().NavigateTo("ProviderSetup?code=bank-code");

        // Act
        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Assert
        using (Assert.Multiple())
        {
            await _openBankingService.DidNotReceiveWithAnyArgs().AddVendorViaAccessCodeAsync(default!, default);
            await Assert.That(cut.Find(".ft-code-row input").GetAttribute("value")).IsEqualTo("bank-code");
        }
    }

    [Test]
    public async Task PickingABankThatConnectsOnItsOwn_StartsTheChoiceAgainThroughItsAggregator()
    {
        // Arrange
        GivenBanks(Bank("tl-alpha", "Alpha"), Bank("tl-beta", "Beta"),
            Bank("FI:Gamma", "Gamma", OpenBankingAggregator.EnableBanking, connectsOnItsOwn: true));

        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Act
        await PickAsync(cut, "Alpha");
        await PickAsync(cut, "Beta");
        await PickAsync(cut, "Gamma");

        // Assert
        using (Assert.Multiple())
        {
            await _openBankingService.Received(1).BuildAuthUrlAsync(
                Arg.Is<ProviderSetupUrl>(x => x.ProviderIds.SequenceEqual(new[] { "tl-alpha", "tl-beta" }) &&
                                             x.Aggregator == OpenBankingAggregator.TrueLayer),
                Arg.Any<CancellationToken>());

            await _openBankingService.Received(1).BuildAuthUrlAsync(
                Arg.Is<ProviderSetupUrl>(x => x.ProviderIds.SequenceEqual(new[] { "FI:Gamma" }) &&
                                             x.Aggregator == OpenBankingAggregator.EnableBanking),
                Arg.Any<CancellationToken>());

            await Assert.That(cut.Markup).Contains("1 chosen");
            await Assert.That(cut.Markup).Contains("FI · Enable Banking");
        }
    }

    [Test]
    public async Task RenewingAStandIn_AsksForItsAggregatorsLink()
    {
        // Arrange
        BankConnectionSummary connection = Connection(
            Authorisation(OpenBankingAggregator.TrueLayer, syncing: true),
            Authorisation(OpenBankingAggregator.EnableBanking, syncing: false));

        GivenConnections(connection);
        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Act
        await cut.InvokeAsync(() => cut.FindAll(".bank-connection__authorisation")
            .Single(x => x.TextContent.Contains("Enable Banking stands by"))
            .QuerySelector("button")!.Click());

        // Assert
        await _openBankingService.Received(1).GetRenewalUrlAsync(connection.ConnectionId,
            OpenBankingAggregator.EnableBanking, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AlsoConnectingThroughAnotherAggregator_OffersOnlyItsBanksForThatConnection()
    {
        // Arrange
        BankConnectionSummary connection = Connection(Authorisation(OpenBankingAggregator.TrueLayer, syncing: true))
            with { CanAlsoConnectThrough = [OpenBankingAggregator.EnableBanking] };

        GivenConnections(connection);

        GivenBanks(Bank("tl-bank", "Bank"),
            Bank("FI:Bank", "Bank", OpenBankingAggregator.EnableBanking, connectsOnItsOwn: true));

        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button")
            .Single(x => x.TextContent.Contains("Also connect through Enable Banking")).Click());

        await PickAsync(cut, "Bank");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll(".ft-list--scroll .ft-list__row").Count).IsEqualTo(1);

            await _openBankingService.Received(1).BuildAuthUrlAsync(
                Arg.Is<ProviderSetupUrl>(x => x.ProviderIds.SequenceEqual(new[] { "FI:Bank" }) &&
                                             x.Aggregator == OpenBankingAggregator.EnableBanking &&
                                             x.ConnectionId == connection.ConnectionId),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task AlsoConnectingThrough_IsOnlyOfferedWhereThatAggregatorListsTheBank()
    {
        // Arrange
        GivenConnections(
            Connection(Authorisation(OpenBankingAggregator.TrueLayer, syncing: true))
                with { Name = "Lloyds", CanAlsoConnectThrough = [OpenBankingAggregator.EnableBanking] },
            Connection(Authorisation(OpenBankingAggregator.TrueLayer, syncing: true))
                with { Name = "Monzo", CanAlsoConnectThrough = [OpenBankingAggregator.EnableBanking] });

        GivenBanks(Bank("tl-lloyds", "Lloyds"), Bank("tl-monzo", "Monzo"),
            Bank("GB:Lloyds Bank", "Lloyds Bank", OpenBankingAggregator.EnableBanking, connectsOnItsOwn: true));

        // Act
        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Assert, only Lloyds is listed by Enable Banking
        await Assert.That(cut.FindAll("button").Count(x => x.TextContent.Contains("Also connect through")))
            .IsEqualTo(1);
    }

    [Test]
    public async Task Searching_KeepsTheChoiceForAnyBank()
    {
        // Arrange
        GivenBanks(Bank("tl-alpha", "Alpha Bank"), Bank("tl-beta", "Beta Bank"),
            Bank("any", "Your bank, picked on their page", OpenBankingAggregator.Plaid, connectsOnItsOwn: true)
                with { StandsForAnyBank = true });

        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Act
        await cut.InvokeAsync(() => cut.Find("input[placeholder='Search banks']").Input("Beta"));

        // Assert
        string rows = string.Join("|", cut.FindAll(".ft-list--scroll .ft-list__row").Select(x => x.TextContent));

        using (Assert.Multiple())
        {
            await Assert.That(rows).Contains("Your bank");
            await Assert.That(rows).Contains("Beta Bank");
            await Assert.That(rows).DoesNotContain("Alpha Bank");
        }
    }

    [Test]
    public async Task SyncSwitch_TurnedOff_PausesTheBank()
    {
        // Arrange
        BankConnectionSummary connection = Connection(Authorisation(OpenBankingAggregator.TrueLayer, syncing: true));
        GivenConnections(connection);
        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Act
        await cut.InvokeAsync(() => cut.Find(".bank-connection__sync input").Change(false));

        // Assert
        await _openBankingService.Received(1).ChangeSyncAsync(connection.ConnectionId,
            Arg.Is<ChangeConnectionSync>(x => x.Paused), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task PausedBank_SaysSoAndThatPlaidStillBills()
    {
        // Arrange
        GivenConnections(Connection(Authorisation(OpenBankingAggregator.Plaid, syncing: true))
            with { SyncPaused = true });

        // Act
        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Assert
        await Assert.That(cut.Markup)
            .Contains("Sync paused, its data stays. Plaid still bills for it until you remove it");
    }

    [Test]
    public async Task Remove_Confirmed_RemovesTheBank()
    {
        // Arrange
        BankConnectionSummary connection = Connection(Authorisation(OpenBankingAggregator.TrueLayer, syncing: true));
        GivenConnections(connection);

        _openBankingService.RemoveConnectionAsync(connection.ConnectionId, Arg.Any<CancellationToken>())
            .Returns(new BankConnectionRemoved());

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task removing = cut.InvokeAsync(() => cut.Find("button[aria-label='Remove Bank']").Click());
        await RowMenu.ConfirmAsync(dialogs, "Remove");
        await removing;

        // Assert
        await _openBankingService.Received(1).RemoveConnectionAsync(connection.ConnectionId,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Remove_Cancelled_KeepsTheBank()
    {
        // Arrange
        GivenConnections(Connection(Authorisation(OpenBankingAggregator.TrueLayer, syncing: true)));
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<ProviderSetup> cut = Render<ProviderSetup>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task removing = cut.InvokeAsync(() => cut.Find("button[aria-label='Remove Bank']").Click());
        await RowMenu.ConfirmAsync(dialogs, "Cancel");
        await removing;

        // Assert
        await _openBankingService.DidNotReceiveWithAnyArgs().RemoveConnectionAsync(default, default);
    }

    private void GivenBanks(params OpenBankingProvider[] banks) =>
        _openBankingService.GetOpenBankingProvidersForClientAsync(Arg.Any<CancellationToken>())
            .Returns(_ => banks.ToAsyncEnumerable());

    private void GivenConnections(params BankConnectionSummary[] connections) =>
        _openBankingService.GetConnectionsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => connections.ToAsyncEnumerable());

    private static OpenBankingProvider Bank(string id, string name,
        OpenBankingAggregator aggregator = OpenBankingAggregator.TrueLayer, bool connectsOnItsOwn = false) => new()
    {
        ProviderId = id,
        DisplayName = name,
        Country = aggregator == OpenBankingAggregator.TrueLayer ? "gb" : "fi",
        LogoUrl = string.Empty,
        Aggregator = aggregator,
        ConnectsOnItsOwn = connectsOnItsOwn
    };

    private static BankConnectionSummary Connection(params BankAuthorisationSummary[] authorisations) => new()
    {
        ConnectionId = Guid.NewGuid(),
        Name = "Bank",
        Logo = [],
        ConsentExpiresAt = new DateTime(2099, 1, 31, 12, 0, 0, DateTimeKind.Utc),
        ConsentState = ConsentState.Active,
        Authorisations = authorisations
    };

    private static BankAuthorisationSummary Authorisation(OpenBankingAggregator aggregator, bool syncing) => new()
    {
        Aggregator = aggregator,
        ConsentExpiresAt = new DateTime(2099, 1, 31, 12, 0, 0, DateTimeKind.Utc),
        ConsentState = ConsentState.Active,
        Syncing = syncing
    };

    /// <summary>
    /// Picks the bank called <paramref name="name"/> from the list.
    /// </summary>
    private static Task PickAsync(IRenderedComponent<ProviderSetup> cut, string name) =>
        cut.InvokeAsync(() => cut.FindAll(".ft-list--scroll .ft-list__row")
            .First(x => x.TextContent.Contains(name)).Click());
}
