using Bunit;
using Bunit.TestDoubles;
using FinanceTracker.Client.Layout;
using FinanceTracker.Contracts.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Unit.Client.Layout;

public class NavMenuTests : ComponentTestBase
{
    private readonly BunitAuthorizationContext _authorization;

    /// <summary>
    /// The menu's headings, with the test data's section last in debug builds.
    /// </summary>
    private static readonly string[] ExpectedHeadings =
    [
        "To review", "Money", "Planning", "Insights", "Settings",
#if DEBUG
        NavMenu.DebugSection
#endif
    ];

    public NavMenuTests()
    {
        _authorization = AddAuthorization();
        _authorization.SetAuthorized("someone");
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Render_GroupsThePagesInOrder()
    {
        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 1, subscriptions: 1);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Headings(cut)).IsEquivalentTo(ExpectedHeadings,
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(LinksUnder(cut, "Money"))
                .IsEquivalentTo([
                        "Accounts", "Transactions", "Documents", "Budgets", "SavingsGoals", "Bills", "Debts", "Assets",
                            "Renewals",
                        "Owed", "SettleUp", "Classifications", "Rules", "Calendar"
                    ],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(LinksUnder(cut, "Planning")).IsEquivalentTo(["Forecast", "PaydayAllocation"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(LinksUnder(cut, "Insights"))
                .IsEquivalentTo(["NetWorth", "Reports", "MonthlyReview", "YearInReview", "TaxYear"],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(LinksUnder(cut, "Settings"))
                .IsEquivalentTo([
                        "ProviderSetup", "HouseholdMembers", "Sharing", NavMenu.NotificationsPath,
                        NavMenu.NotificationSettingsPath, "YourData", "ApiTokens"
                    ],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Render_DashboardAndReviews_PinnedAboveTheSections()
    {
        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 1, subscriptions: 0);

        // Assert
        await Assert.That(cut.FindAll(".ft-nav__pinned a.mud-nav-link").Select(static x => x.GetAttribute("href")
            ?? string.Empty))
            .IsEquivalentTo(["", NavMenu.TransfersReviewPath], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task SectionHeading_Clicked_ClosesItAndTheBrowserRemembers()
    {
        // Arrange
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 0);

        // Act
        await cut.InvokeAsync(() => SectionToggle(cut, NavMenu.PlanningSection).Click());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(SectionToggle(cut, NavMenu.PlanningSection).GetAttribute("aria-expanded"))
                .IsEqualTo("false");

            await Assert.That(cut.FindAll("a[href='Forecast']")).IsEmpty();
            await Assert.That(cut.FindAll("a[href='Accounts']").Count).IsEqualTo(1);

            await Assert.That(JSInterop.Invocations["ftRememberClosedNavSections"].Single().Arguments)
                .IsEquivalentTo(new object?[] { new[] { NavMenu.PlanningSection } });
        }
    }

    [Test]
    public async Task SectionHeading_ClickedTwice_OpensItAgain()
    {
        // Arrange
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 0);
        await cut.InvokeAsync(() => SectionToggle(cut, NavMenu.MoneySection).Click());

        // Act
        await cut.InvokeAsync(() => SectionToggle(cut, NavMenu.MoneySection).Click());

        // Assert
        await Assert.That(cut.FindAll("a[href='Accounts']").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Render_SectionsClosedBefore_StayClosed()
    {
        // Arrange
        JSInterop.Setup<string[]>("ftClosedNavSections").SetResult([NavMenu.InsightsSection]);

        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 0);

        // Assert
        cut.WaitForState(() => cut.FindAll("a[href='NetWorth']").Count == 0);
        await Assert.That(cut.FindAll("a[href='Accounts']").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Render_NothingToReview_HidesTheReviewGroup()
    {
        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 0);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Headings(cut)).DoesNotContain("To review");
            await Assert.That(cut.FindAll($"a[href='{NavMenu.TransfersReviewPath}']")).IsEmpty();
            await Assert.That(cut.FindAll($"a[href='{NavMenu.SubscriptionsReviewPath}']")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_OnlySubscriptionsToReview_ShowsOnlyThemWithTheirCount()
    {
        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 4);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(LinksUnder(cut, "To review")).IsEquivalentTo([NavMenu.SubscriptionsReviewPath]);

            await Assert
                .That(cut.Find($"a[href='{NavMenu.SubscriptionsReviewPath}'] .ft-nav__count").TextContent.Trim())
                .IsEqualTo("4");
        }
    }

    [Test]
    [Arguments(0, 0)]
    [Arguments(2, 1)]
    public async Task Render_UnreadNotifications_CountedBesideTheirLinkWhenThereAreAny(int unread, int counts)
    {
        // Act
        IRenderedComponent<NavMenu> cut = Render<NavMenu>(p => p.Add(x => x.UnreadNotifications, unread));

        // Assert
        IReadOnlyList<AngleSharp.Dom.IElement> count = cut.FindAll(".mud-nav-group .ft-nav__count");

        using (Assert.Multiple())
        {
            await Assert.That(count.Count).IsEqualTo(counts);
            await Assert.That(count.All(x => x.GetAttribute("aria-label") == $"{unread} unread")).IsTrue();
        }
    }

    [Test]
    [Arguments("Notifications", true)]
    [Arguments("Notifications/Settings", true)]
    [Arguments("Budgets", false)]
    public async Task Render_OnANotificationsPage_OpensTheirGroup(string path, bool open)
    {
        // Arrange
        Services.GetRequiredService<NavigationManager>().NavigateTo(path);

        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 0);

        // Assert
        await Assert.That(cut.Find(".mud-nav-group [aria-expanded]").GetAttribute("aria-expanded"))
            .IsEqualTo(open.ToString().ToLowerInvariant());
    }

    [Test]
    [Arguments("Review")]
    [Arguments("review?from=dashboard")]
    public async Task Render_OnTheReviewPageWithNothingLeft_KeepsItsLink(string path)
    {
        // Arrange
        Services.GetRequiredService<NavigationManager>().NavigateTo(path);

        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 0);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(LinksUnder(cut, "To review")).IsEquivalentTo([NavMenu.TransfersReviewPath]);
            await Assert.That(cut.FindAll(".ft-nav__count")).IsEmpty();
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Render_Settings_OnlyForAdmins(bool admin)
    {
        // Arrange
        if (admin)
        {
            _authorization.SetRoles(FinTrackRoles.Admin);
        }

        // Act
        IRenderedComponent<NavMenu> cut = RenderMenu(transfers: 0, subscriptions: 0);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Headings(cut).Contains(NavMenu.AdminSettingsSection)).IsEqualTo(admin);
            await Assert.That(cut.FindAll("a[href='Automation']").Count).IsEqualTo(admin ? 1 : 0);
        }
    }

    private IRenderedComponent<NavMenu> RenderMenu(int transfers, int subscriptions) =>
        Render<NavMenu>(p => p
            .Add(x => x.TransfersToReview, transfers)
            .Add(x => x.SubscriptionsToReview, subscriptions));

    private static AngleSharp.Dom.IElement SectionToggle(IRenderedComponent<NavMenu> cut, string section) =>
        cut.FindAll(".ft-nav-section__toggle").Single(x => x.TextContent.Trim() == section);

    private static List<string> Headings(IRenderedComponent<NavMenu> cut) =>
        cut.FindAll(".ft-nav__heading").Select(static x => x.TextContent.Trim()).ToList();

    /// <summary>
    /// The links between the heading <paramref name="heading"/> and the next one.
    /// </summary>
    private static List<string> LinksUnder(IRenderedComponent<NavMenu> cut, string heading)
    {
        List<string> links = [];
        bool under = false;

        foreach (AngleSharp.Dom.IElement element in cut.FindAll(".ft-nav__heading, a.mud-nav-link"))
        {
            if (element.ClassList.Contains("ft-nav__heading"))
            {
                under = element.TextContent.Trim() == heading;
                continue;
            }

            if (under)
            {
                links.Add(element.GetAttribute("href") ?? string.Empty);
            }
        }

        return links;
    }
}
