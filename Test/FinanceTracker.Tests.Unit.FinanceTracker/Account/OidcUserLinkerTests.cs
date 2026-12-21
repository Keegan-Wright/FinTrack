using System.Security.Claims;
using FinanceTracker.Components.Account;
using FinanceTracker.Contracts.Auth;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.FinanceTracker.Account;

public class OidcUserLinkerTests : InfrastructureTestBase
{
    private const string OidcSubject = "authelia-subject";
    private const string Email = "jane@test.local";

    private readonly ISelfHouseholdMembers _selfHouseholdMembers = Substitute.For<ISelfHouseholdMembers>();
    private ServiceProvider _services = null!;
    private AsyncServiceScope _scope;

    private UserManager<FinanceTrackerUser> UserManager =>
        _scope.ServiceProvider.GetRequiredService<UserManager<FinanceTrackerUser>>();

    private OidcUserLinker Subject => _scope.ServiceProvider.GetRequiredService<OidcUserLinker>();

    [Before(Test)]
    public void SetupIdentity()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddScoped(_ => DbContextFactory.CreateDbContext());

        services.AddIdentityCore<FinanceTrackerUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<FinanceTrackerRole>()
            .AddEntityFrameworkStores<FinanceTrackerContext>();

        services.AddSingleton(_selfHouseholdMembers);
        services.AddScoped<OidcUserLinker>();

        _services = services.BuildServiceProvider();
        _scope = _services.CreateAsyncScope();
    }

    [After(Test)]
    public async Task CleanupIdentityAsync()
    {
        await _scope.DisposeAsync();
        await _services.DisposeAsync();
    }

    [Test]
    public async Task FindOrCreateAsync_ForANewSubjectCreatesTheUserWithoutTheFirstUserRule()
    {
        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal());

        // Assert
        await Assert.That(user).IsNotNull();
        IList<Claim> claims = await UserManager.GetClaimsAsync(user!);

        using (Assert.Multiple())
        {
            await Assert.That(user!.OpenIdConnectSubject).IsEqualTo(OidcSubject);
            await Assert.That(user.UserName).IsEqualTo("jane");
            await Assert.That(user.Email).IsEqualTo(Email);
            await Assert.That(user.FirstName).IsEqualTo("Jane");
            await Assert.That(user.LastName).IsEqualTo("Doe");
            await Assert.That(user.EmailConfirmed).IsTrue();
            await Assert.That(claims.Any(x => x is { Type: CustomClaims.FirstName, Value: "Jane" })).IsTrue();
            await _selfHouseholdMembers.Received(1).EnsureForAsync(user.Id, Arg.Any<CancellationToken>());

            // The first user, but the provider's admins group decides, see MatchAdminRoleAsync
            await Assert.That(await UserManager.IsInRoleAsync(user, FinTrackRoles.Admin)).IsFalse();
        }
    }

    [Test]
    public async Task FindOrCreateAsync_WhenThePreferredUsernameIsTaken_UsesTheEmail()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser("jane"));

        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(user!.UserName).IsEqualTo(Email);
            await Assert.That(await UserManager.IsInRoleAsync(user, FinTrackRoles.Admin)).IsFalse();
        }
    }

    [Test]
    public async Task FindOrCreateAsync_ForALinkedSubjectReturnsItsUser()
    {
        // Arrange, under another email, it may have changed at the provider since
        await Scenario.Do(s => s.UserScenario.WithUser("jdoe"))
            .Do(s => s.UserScenario.WithOidcSubject("jdoe", OidcSubject));

        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(user!.Id).IsEqualTo(Scenario.UserMappings["jdoe"]);
            await Assert.That(await UserManager.Users.CountAsync()).IsEqualTo(1);
        }
    }

    [Test]
    public async Task FindOrCreateAsync_LinkedBeforeEmailsWereConfirmed_ConfirmsTheVerifiedEmail()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser("jdoe"))
            .Do(s => s.UserScenario.WithEmail("jdoe", Email))
            .Do(s => s.UserScenario.WithOidcSubject("jdoe", OidcSubject))
            .Do(s => s.UserScenario.WithUnconfirmedEmail("jdoe"));

        // Act
        await Subject.FindOrCreateAsync(Principal());

        // Assert
        FinanceTrackerUser? stored = await UserManager.FindByIdAsync(Scenario.UserMappings["jdoe"].ToString());
        await Assert.That(stored!.EmailConfirmed).IsTrue();
    }

    [Test]
    [Arguments("other@test.local", "true")]
    [Arguments(Email, "false")]
    public async Task FindOrCreateAsync_LinkedWithAnUnverifiedOrOtherEmail_LeavesItUnconfirmed(string email,
        string emailVerified)
    {
        // Arrange, the provider vouches for its own email, not one that's changed here since
        await Scenario.Do(s => s.UserScenario.WithUser("jdoe"))
            .Do(s => s.UserScenario.WithEmail("jdoe", email))
            .Do(s => s.UserScenario.WithOidcSubject("jdoe", OidcSubject))
            .Do(s => s.UserScenario.WithUnconfirmedEmail("jdoe"));

        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal(emailVerified: emailVerified));

        // Assert, still signed in
        FinanceTrackerUser? stored = await UserManager.FindByIdAsync(Scenario.UserMappings["jdoe"].ToString());

        using (Assert.Multiple())
        {
            await Assert.That(user).IsNotNull();
            await Assert.That(stored!.EmailConfirmed).IsFalse();
        }
    }

    [Test]
    public async Task FindOrCreateAsync_ForALocalUserWithTheEmail_LinksThem()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser("jdoe"))
            .Do(s => s.UserScenario.WithEmail("jdoe", Email))
            .Do(s => s.UserScenario.WithUnconfirmedEmail("jdoe"));

        Guid localId = Scenario.UserMappings["jdoe"];

        // Act, the provider checked the email is theirs
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal());

        // Assert
        FinanceTrackerUser? stored = await UserManager.FindByIdAsync(localId.ToString());

        using (Assert.Multiple())
        {
            await Assert.That(user!.Id).IsEqualTo(localId);
            await Assert.That(stored!.OpenIdConnectSubject).IsEqualTo(OidcSubject);
            await Assert.That(stored.EmailConfirmed).IsTrue();
        }
    }

    [Test]
    public async Task FindOrCreateAsync_WhenTheEmailsUserIsLinkedElsewhere_Rejects()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser("jdoe"))
            .Do(s => s.UserScenario.WithEmail("jdoe", Email))
            .Do(s => s.UserScenario.WithOidcSubject("jdoe", "another-subject"));

        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal());

        // Assert
        await Assert.That(user).IsNull();
    }

    [Test]
    [Arguments(null)]
    [Arguments("false")]
    public async Task FindOrCreateAsync_WithoutAVerifiedEmail_Rejects(string? emailVerified)
    {
        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal(emailVerified: emailVerified));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(user).IsNull();
            await Assert.That(await UserManager.Users.CountAsync()).IsEqualTo(0);
        }
    }

    [Test]
    public async Task FindOrCreateAsync_FromUserInfo_AcceptsItsBooleanText()
    {
        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal(emailVerified: "True"));

        // Assert
        await Assert.That(user).IsNotNull();
    }

    [Test]
    public async Task FindOrCreateAsync_WithoutASubjectRejects()
    {
        // Act
        FinanceTrackerUser? user = await Subject.FindOrCreateAsync(Principal(subject: null));

        // Assert
        await Assert.That(user).IsNull();
    }

    [Test]
    public async Task MatchAdminRoleAsync_InTheAdminsGroup_MakesThemAnAdmin()
    {
        // Arrange
        FinanceTrackerUser user = (await Subject.FindOrCreateAsync(Principal()))!;
        await AddAdminRoleAsync();

        // Act
        await Subject.MatchAdminRoleAsync(user, Principal(groups: ["family", OidcUserLinker.AdminsGroup]));

        // Assert
        await Assert.That(await UserManager.IsInRoleAsync(user, FinTrackRoles.Admin)).IsTrue();
    }

    [Test]
    public async Task MatchAdminRoleAsync_NoLongerInTheAdminsGroup_TakesTheirRole()
    {
        // Arrange
        FinanceTrackerUser user = (await Subject.FindOrCreateAsync(Principal()))!;
        await AddAdminRoleAsync();
        await UserManager.AddToRoleAsync(user, FinTrackRoles.Admin);

        // Act
        await Subject.MatchAdminRoleAsync(user, Principal(groups: ["family"]));

        // Assert
        await Assert.That(await UserManager.IsInRoleAsync(user, FinTrackRoles.Admin)).IsFalse();
    }

    [Test]
    public async Task MatchAdminRoleAsync_NotInTheAdminsGroupAndNotAnAdmin_LeavesThemBe()
    {
        // Arrange
        FinanceTrackerUser user = (await Subject.FindOrCreateAsync(Principal()))!;
        await AddAdminRoleAsync();

        // Act
        await Subject.MatchAdminRoleAsync(user, Principal());

        // Assert
        await Assert.That(await UserManager.IsInRoleAsync(user, FinTrackRoles.Admin)).IsFalse();
    }

    /// <summary>
    /// Adds the admin role, as starting the app does.
    /// </summary>
    private async Task AddAdminRoleAsync()
    {
        RoleManager<FinanceTrackerRole> roles =
            _scope.ServiceProvider.GetRequiredService<RoleManager<FinanceTrackerRole>>();

        await roles.CreateAsync(new FinanceTrackerRole { Name = FinTrackRoles.Admin });
    }

    private static ClaimsPrincipal Principal(string? subject = OidcSubject, string? emailVerified = "true",
        string[]? groups = null)
    {
        List<Claim> claims =
        [
            new(OidcUserLinker.Email, Email),
            new(OidcUserLinker.GivenName, "Jane"),
            new(OidcUserLinker.FamilyName, "Doe"),
            new(OidcUserLinker.PreferredUsername, "jane")
        ];

        if (subject is not null)
        {
            claims.Add(new Claim(OidcUserLinker.Subject, subject));
        }

        if (emailVerified is not null)
        {
            claims.Add(new Claim(OidcUserLinker.EmailVerified, emailVerified));
        }

        foreach (string group in groups ?? [])
        {
            claims.Add(new Claim(OidcUserLinker.Groups, group));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "oidc"));
    }
}
