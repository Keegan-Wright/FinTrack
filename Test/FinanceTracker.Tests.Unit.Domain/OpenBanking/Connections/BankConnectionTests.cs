using FinanceTracker.Domain.OpenBanking.Connections;

namespace FinanceTracker.Tests.Unit.Domain.OpenBanking.Connections;

[Category("Domain")]
public class BankConnectionTests
{
    private static readonly DateTime IssuedAt = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task BankConnection_ValidConstruction_SetsProperties()
    {
        var userId = Guid.NewGuid();
        byte[] logo = [1, 2, 3];
        DateTime consentGrantedAt = new(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);

        var connection = new BankConnection(userId, "ob-bank", "Bank", "access-code", ["accounts", "balance"], logo,
            consentGrantedAt, consentGrantedAt.AddDays(90));

        using (Assert.Multiple())
        {
            await Assert.That(connection.UserId).IsEqualTo(userId);
            await Assert.That(connection.Syncing.ExternalProviderId).IsEqualTo("ob-bank");
            await Assert.That(connection.Name).IsEqualTo("Bank");
            await Assert.That(connection.Syncing.AccessCode).IsEqualTo("access-code");
            await Assert.That(connection.Logo).IsEquivalentTo(logo);
            await Assert.That(connection.Syncing.Scopes).IsEquivalentTo(["accounts", "balance"]);
            await Assert.That(connection.Syncing.ConsentGrantedAt).IsEqualTo(consentGrantedAt);
            await Assert.That(connection.Syncing.AccessTokens.Count).IsEqualTo(0);
            await Assert.That(connection.Syncing.ActiveToken).IsNull();
        }
    }

    [Test]
    public async Task BankConnection_DuplicateScopes_AreStoredOnce()
    {
        var connection = new BankConnection(Guid.NewGuid(), "ob-bank", "Bank", "code", ["accounts", "accounts", "info"],
            [], DateTime.UtcNow, DateTime.UtcNow.AddDays(90));

        await Assert.That(connection.Syncing.Scopes).IsEquivalentTo(["accounts", "info"]);
    }

    [Test]
    [Arguments("", "Bank", "code")]
    [Arguments(" ", "Bank", "code")]
    [Arguments("ob-bank", "", "code")]
    [Arguments("ob-bank", "Bank", "")]
    public void BankConnection_InvalidConstruction_Throws_ArgumentException(string externalProviderId, string name,
        string accessCode)
    {
        Assert.Throws<ArgumentException>(() =>
            _ = new BankConnection(Guid.NewGuid(), externalProviderId, name, accessCode, [], [], DateTime.UtcNow,
                DateTime.UtcNow.AddDays(90)));
    }

    [Test]
    public void BankConnection_NullLogo_Throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            _ = new BankConnection(Guid.NewGuid(), "ob-bank", "Bank", "code", [], null!, DateTime.UtcNow,
                DateTime.UtcNow.AddDays(90)));
    }

    [Test]
    public void BankConnection_NullScopes_Throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            _ = new BankConnection(Guid.NewGuid(), "ob-bank", "Bank", "code", null!, [], DateTime.UtcNow,
                DateTime.UtcNow.AddDays(90)));
    }

    [Test]
    public void BankConnection_EmptyUserId_Throws_ArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = new BankConnection(Guid.Empty, "ob-bank", "Bank", "code", [], [], DateTime.UtcNow,
                DateTime.UtcNow.AddDays(90)));
    }

    [Test]
    public async Task BankConnection_IssueToken_BecomesActiveToken()
    {
        BankConnection connection = BuildConnection();

        AccessToken token = connection.Syncing.IssueToken("token", "refresh", IssuedAt, 3600);

        using (Assert.Multiple())
        {
            await Assert.That(connection.Syncing.ActiveToken).IsEqualTo(token);
            await Assert.That(connection.Syncing.AccessTokens.Count).IsEqualTo(1);
            await Assert.That(token.Token).IsEqualTo("token");
            await Assert.That(token.RefreshToken).IsEqualTo("refresh");
            await Assert.That(token.IssuedAt).IsEqualTo(IssuedAt);
            await Assert.That(token.ExpiresAt).IsEqualTo(IssuedAt.AddHours(1));
            await Assert.That(token.IsRevoked).IsFalse();
            await Assert.That(token.RevokedAt).IsNull();
        }
    }

    [Test]
    public async Task BankConnection_IssueToken_RevokesPreviousTokenAtIssueTime()
    {
        BankConnection connection = BuildConnection();
        AccessToken first = connection.Syncing.IssueToken("first", "refresh", IssuedAt, 3600);
        DateTime refreshedAt = IssuedAt.AddMinutes(30);

        AccessToken second = connection.Syncing.IssueToken("second", "refresh", refreshedAt, 3600);

        using (Assert.Multiple())
        {
            await Assert.That(connection.Syncing.ActiveToken).IsEqualTo(second);
            await Assert.That(connection.Syncing.AccessTokens.Count).IsEqualTo(2);
            await Assert.That(first.IsRevoked).IsTrue();
            await Assert.That(first.RevokedAt).IsEqualTo(refreshedAt);
        }
    }

    [Test]
    [Arguments("", "refresh", 3600)]
    [Arguments("token", "", 3600)]
    [Arguments("token", "refresh", 0)]
    [Arguments("token", "refresh", -1)]
    public void BankConnection_IssueToken_Invalid_Throws_ArgumentException(string token, string refreshToken,
        int expiresInSeconds)
    {
        BankConnection connection = BuildConnection();

        Assert.Throws<ArgumentException>(() =>
            connection.Syncing.IssueToken(token, refreshToken, IssuedAt, expiresInSeconds));
    }

    [Test]
    public async Task AccessToken_IsExpired_FromExpiryTime()
    {
        AccessToken token = BuildConnection().Syncing.IssueToken("token", "refresh", IssuedAt, 60);

        using (Assert.Multiple())
        {
            await Assert.That(token.IsExpired(IssuedAt.AddSeconds(59))).IsFalse();
            await Assert.That(token.IsExpired(IssuedAt.AddSeconds(60))).IsTrue();
            await Assert.That(token.IsExpired(IssuedAt.AddSeconds(61))).IsTrue();
        }
    }

    [Test]
    public async Task BankConnection_RevokeActiveToken_LeavesNoActiveToken()
    {
        BankConnection connection = BuildConnection();
        AccessToken token = connection.Syncing.IssueToken("token", "refresh", IssuedAt, 3600);
        DateTime revokedAt = IssuedAt.AddDays(1);

        connection.Syncing.RevokeActiveToken(revokedAt);

        using (Assert.Multiple())
        {
            await Assert.That(connection.Syncing.ActiveToken).IsNull();
            await Assert.That(token.RevokedAt).IsEqualTo(revokedAt);
        }
    }

    [Test]
    public async Task BankConnection_RevokeActiveToken_WithoutToken_DoesNothing()
    {
        BankConnection connection = BuildConnection();

        connection.Syncing.RevokeActiveToken(IssuedAt);

        await Assert.That(connection.Syncing.AccessTokens.Count).IsEqualTo(0);
    }

    [Test]
    public async Task BankConnection_AuthoriseAgain_ReplacesConsentAndRevokesActiveToken()
    {
        BankConnection connection = BuildConnection();
        AccessToken token = connection.Syncing.IssueToken("token", "refresh", IssuedAt, 3600);
        DateTime reauthenticatedAt = IssuedAt.AddHours(1);

        connection.Authorise(BankAggregator.TrueLayer, "ob-bank", "new-code", ["transactions", "transactions"],
            reauthenticatedAt, reauthenticatedAt.AddDays(90));

        using (Assert.Multiple())
        {
            await Assert.That(connection.Syncing.AccessCode).IsEqualTo("new-code");
            await Assert.That(connection.Syncing.Scopes).IsEquivalentTo(["transactions"]);
            await Assert.That(connection.Syncing.ConsentGrantedAt).IsEqualTo(reauthenticatedAt);
            await Assert.That(connection.ConsentExpiresAt).IsEqualTo(reauthenticatedAt.AddDays(90));
            await Assert.That(connection.Syncing.ActiveToken).IsNull();
            await Assert.That(token.RevokedAt).IsEqualTo(reauthenticatedAt);
        }
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    public void BankConnection_AuthoriseAgain_InvalidCode_Throws_ArgumentException(string accessCode)
    {
        BankConnection connection = BuildConnection();

        Assert.Throws<ArgumentException>(() =>
            connection.Authorise(BankAggregator.TrueLayer, "ob-bank", accessCode, [], DateTime.UtcNow,
                DateTime.UtcNow.AddDays(90)));
    }

    [Test]
    public void BankConnection_AuthoriseAgain_NullScopes_Throws_ArgumentNullException()
    {
        BankConnection connection = BuildConnection();

        Assert.Throws<ArgumentNullException>(() =>
            connection.Authorise(BankAggregator.TrueLayer, "ob-bank", "code", null!, DateTime.UtcNow,
                DateTime.UtcNow.AddDays(90)));
    }

    [Test]
    public void BankConnection_AuthoriseAgain_ExpiryNotAfterGrant_Throws_ArgumentOutOfRangeException()
    {
        BankConnection connection = BuildConnection();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            connection.Authorise(BankAggregator.TrueLayer, "ob-bank", "code", [], IssuedAt, IssuedAt));
    }

    [Test]
    public async Task BankConnection_HasConsentLapsed_FromTheProvidersExpiry()
    {
        BankConnection connection = BuildConnection();

        using (Assert.Multiple())
        {
            await Assert.That(connection.HasConsentLapsed(ExpiresAt.AddTicks(-1))).IsFalse();
            await Assert.That(connection.HasConsentLapsed(ExpiresAt)).IsTrue();
        }
    }

    [Test]
    public async Task BankConnection_NeedsRenewal_FromTheRenewalWindowBeforeExpiry()
    {
        BankConnection connection = BuildConnection();
        DateTime windowOpens = ExpiresAt - BankConnection.RenewalWindow;

        using (Assert.Multiple())
        {
            await Assert.That(connection.NeedsRenewal(windowOpens.AddTicks(-1))).IsFalse();
            await Assert.That(connection.NeedsRenewal(windowOpens)).IsTrue();
            await Assert.That(connection.NeedsRenewal(ExpiresAt.AddDays(1))).IsTrue();
        }
    }

    [Test]
    public async Task BankConnection_RefreshTokenForRenewal_IsTheLatestEvenOnceRevoked()
    {
        BankConnection connection = BuildConnection();
        connection.Syncing.IssueToken("first", "first-refresh", IssuedAt, 3600);
        connection.Syncing.IssueToken("second", "second-refresh", IssuedAt.AddHours(1), 3600);
        connection.Syncing.RevokeActiveToken(ExpiresAt);

        await Assert.That(connection.Syncing.RefreshTokenForRenewal()).IsEqualTo("second-refresh");
    }

    [Test]
    public void BankConnection_RefreshTokenForRenewal_NoTokens_Throws_InvalidOperationException()
    {
        BankConnection connection = BuildConnection();

        Assert.Throws<InvalidOperationException>(() => connection.Syncing.RefreshTokenForRenewal());
    }

    [Test]
    [Arguments(0, true)]
    [Arguments(5, true)]
    [Arguments(44, true)]
    [Arguments(45, false)]
    [Arguments(240, false)]
    public async Task IsWithinStrongAuthentication_OnlyForTheFirstMinutesAfterAuthenticating(int minutesLater,
        bool within)
    {
        BankConnection connection = BuildConnection();

        await Assert.That(connection.Syncing.IsWithinEnhancedAuthenticationWindow(IssuedAt.AddMinutes(minutesLater)))
            .IsEqualTo(within);
    }

    [Test]
    public async Task IsWithinStrongAuthentication_RenewingStartsTheWindowAgain()
    {
        // Arrange, a connection authenticated a month ago
        BankConnection connection = BuildConnection();
        DateTime renewedAt = IssuedAt.AddDays(30);

        // Act
        connection.Authorise(BankAggregator.TrueLayer, "ob-bank", "new-code", ["accounts"], renewedAt,
            renewedAt.AddDays(90));

        // Assert
        await Assert.That(connection.Syncing.IsWithinEnhancedAuthenticationWindow(renewedAt.AddMinutes(1))).IsTrue();
    }

    [Test]
    public async Task Authorise_AnotherAggregator_AddsItBesideTheFirstWhichStillSyncs()
    {
        // Arrange
        BankConnection connection = BuildConnection();

        // Act
        BankAuthorisation added = connection.Authorise(BankAggregator.EnableBanking, "Bank-GB", "eb-code",
            ["accounts"], IssuedAt, ExpiresAt.AddDays(90));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(connection.Authorisations.Count).IsEqualTo(2);
            await Assert.That(connection.AuthorisationThrough(BankAggregator.EnableBanking)).IsEqualTo(added);
            await Assert.That(added.ExternalProviderId).IsEqualTo("Bank-GB");
            await Assert.That(connection.SyncsThrough).IsEqualTo(BankAggregator.TrueLayer);
        }
    }

    [Test]
    public async Task Consent_WithTwoAuthorisations_LastsUntilTheLaterEnds()
    {
        // Arrange, the second lasts 90 days longer
        BankConnection connection = BuildConnection();
        DateTime laterExpiry = ExpiresAt.AddDays(90);
        connection.Authorise(BankAggregator.EnableBanking, "Bank-GB", "eb-code", [], IssuedAt, laterExpiry);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(connection.ConsentExpiresAt).IsEqualTo(laterExpiry);
            await Assert.That(connection.HasConsentLapsed(ExpiresAt)).IsFalse();
            await Assert.That(connection.NeedsRenewal(ExpiresAt)).IsFalse();
            await Assert.That(connection.HasConsentLapsed(laterExpiry)).IsTrue();
        }
    }

    [Test]
    public async Task ChooseSyncing_SyncingOneLapsed_MovesToOneThatCan()
    {
        // Arrange, TrueLayer's consent has ended, Enable Banking's lasts
        BankConnection connection = BuildConnection();
        connection.Syncing.IssueToken("token", "refresh", IssuedAt, 3600);

        BankAuthorisation standIn = connection.Authorise(BankAggregator.EnableBanking, "Bank-GB", "eb-code", [],
            IssuedAt, ExpiresAt.AddDays(90));

        standIn.IssueToken("eb-token", "eb-refresh", IssuedAt, 3600);

        // Act
        bool moved = connection.ChooseSyncing(ExpiresAt);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved).IsTrue();
            await Assert.That(connection.SyncsThrough).IsEqualTo(BankAggregator.EnableBanking);
            await Assert.That(connection.Syncing).IsEqualTo(standIn);
        }
    }

    [Test]
    public async Task ChooseSyncing_SyncingOneCanStill_StaysPut()
    {
        // Arrange, both can sync
        BankConnection connection = BuildConnection();
        connection.Syncing.IssueToken("token", "refresh", IssuedAt, 3600);

        connection.Authorise(BankAggregator.EnableBanking, "Bank-GB", "eb-code", [], IssuedAt, ExpiresAt.AddDays(90))
            .IssueToken("eb-token", "eb-refresh", IssuedAt, 3600);

        // Act
        bool moved = connection.ChooseSyncing(IssuedAt.AddDays(1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved).IsFalse();
            await Assert.That(connection.SyncsThrough).IsEqualTo(BankAggregator.TrueLayer);
        }
    }

    [Test]
    public async Task ChooseSyncing_NoOtherCanSync_StaysPut()
    {
        // Arrange, the other has no token
        BankConnection connection = BuildConnection();
        connection.Authorise(BankAggregator.EnableBanking, "Bank-GB", "eb-code", [], IssuedAt, ExpiresAt.AddDays(90));

        // Act
        bool moved = connection.ChooseSyncing(ExpiresAt);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved).IsFalse();
            await Assert.That(connection.SyncsThrough).IsEqualTo(BankAggregator.TrueLayer);
        }
    }

    [Test]
    public async Task RevokeLapsed_OnlyRevokesTheTokensOfConsentsThatEnded()
    {
        // Arrange
        BankConnection connection = BuildConnection();
        AccessToken lapsed = connection.Syncing.IssueToken("token", "refresh", IssuedAt, 3600);

        AccessToken lasting = connection.Authorise(BankAggregator.EnableBanking, "Bank-GB", "eb-code", [], IssuedAt,
            ExpiresAt.AddDays(90)).IssueToken("eb-token", "eb-refresh", IssuedAt, 3600);

        // Act
        connection.RevokeLapsed(ExpiresAt);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(lapsed.RevokedAt).IsEqualTo(ExpiresAt);
            await Assert.That(lasting.IsRevoked).IsFalse();
        }
    }

    [Test]
    public async Task PauseSync_ThenResumeSync_SyncsAgainWithTheOldFailureForgotten()
    {
        // Arrange
        BankConnection connection = BuildConnection();
        connection.RecordSyncFailed(IssuedAt);

        // Act
        connection.PauseSync();
        bool pausedWhilePaused = connection.SyncPaused;
        connection.ResumeSync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pausedWhilePaused).IsTrue();
            await Assert.That(connection.SyncPaused).IsFalse();
            await Assert.That(connection.SyncFailingSince).IsNull();
        }
    }

    [Test]
    public async Task New_HasNoLogo_ReadsItAsEmpty()
    {
        // Act
        BankConnection connection = new(Guid.NewGuid(), "ob-bank", "Bank", "code", [], [], IssuedAt, ExpiresAt);

        // Assert
        await Assert.That(connection.Logo).IsEmpty();
    }

    private static DateTime ExpiresAt => IssuedAt.AddDays(90);

    private static BankConnection BuildConnection() =>
        new(Guid.NewGuid(), "ob-bank", "Bank", "code", ["accounts"], [1], IssuedAt, ExpiresAt);
}
