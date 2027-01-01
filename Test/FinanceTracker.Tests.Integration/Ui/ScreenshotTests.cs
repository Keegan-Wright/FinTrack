using System.Globalization;
using System.Text;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Contracts.Tokens;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using CustomClassification = FinanceTracker.Domain.Classifications.CustomClassification;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Takes the README's screenshots, of six months of made up data (<see cref="ScreenshotUser"/>), and the docs' own.
/// Explicit, so it only runs when asked for.
/// <code>
/// dotnet test --project Test/FinanceTracker.Tests.Integration -- --treenode-filter '/*/*/ScreenshotTests/*'
/// </code>
/// The images are written to <c>Docs/images</c>.
/// </summary>
[Explicit]
[ParallelLimiter<UiParallelLimit>]
public class ScreenshotTests : UiTestBase
{
    private const string ImagesFolder = "Docs/images";
    private const string RuleId = "{rule}";
    private const string LinkId = "{link}";

    /// <summary>
    /// Each page, and the name its images are saved under.
    /// </summary>
    private static readonly (string Path, string Name)[] Pages =
    [
        ("/", "dashboard"),
        ("/Accounts", "accounts"),
        ("/Transactions", "transactions"),
        ("/Bills", "bills"),
        ("/NetWorth", "net-worth"),
        ($"/Rules/{RuleId}", "rule"),
        ($"/Sharing/{LinkId}", "sharing")
    ];

    public static IEnumerable<(string Path, string Name, ScreenSize Screen)> PagesOnEachScreen()
    {
        foreach ((string path, string name) in Pages)
        {
            yield return (path, name, ScreenSize.Desktop);
            yield return (path, name, ScreenSize.Phone);
        }
    }

    [Test]
    [MethodDataSource(nameof(PagesOnEachScreen))]
    public async Task Page_IsCaptured(string path, string name, ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);

        if (path.Contains(LinkId, StringComparison.Ordinal))
        {
            Guid linkId = await ShareWithAPartnerAsync(user, screen);
            path = path.Replace(LinkId, linkId.ToString(), StringComparison.Ordinal);
        }

        path = path.Replace(RuleId, Scenario.RuleMappings[ScreenshotUser.RuleName].ToString(),
            StringComparison.Ordinal);

        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, path);
        await WaitUntilLoadedAsync(page);
        await page.Locator(".ft-page-header__title").WaitForAsync();

        // Charts animate in
        await page.WaitForTimeoutAsync(1500);

        // Toasts from work the setup set off, e.g. sharing refreshing the accounts, aren't part of the page
        await page.EvaluateAsync("() => document.querySelectorAll('.mud-snackbar').forEach(x => x.remove())");

        string file =
            Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"{name}-{screen.Name.ToLowerInvariant()}.png");

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    public static IEnumerable<ScreenSize> DesktopAndPhone()
    {
        yield return ScreenSize.Desktop;
        yield return ScreenSize.Phone;
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task TwoFactorSetup_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the two-factor docs. The key and QR code are a throwaway user's, named per screen as
        // usernames are unique
        string username = $"{ScreenshotUser.FirstName}.{screen.Name}".ToLowerInvariant();
        SignedInUser user = await RegisterUserAsync(username, firstName: ScreenshotUser.FirstName);
        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/YourProfile");
        await page.GetByRole(AriaRole.Tab, new PageGetByRoleOptions { Name = "Security" }).ClickAsync();

        // Act
        await Button(page, "Set up two-factor sign in").ClickAsync();
        await page.Locator(".ft-two-factor__key").WaitForAsync();

        // The tab's underline slides across
        await page.WaitForTimeoutAsync(1000);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"two-factor-setup-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task PushNotifications_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the phone docs. Turned on with a stand in subscription, the test browser has no push service
        using WebhookCatcher pushService = new(System.Net.HttpStatusCode.Created);
        using WebPushTestBrowser browser = new();
        string username = $"{ScreenshotUser.FirstName}.push.{screen.Name}".ToLowerInvariant();
        SignedInUser user = await RegisterUserAsync(username, firstName: ScreenshotUser.FirstName);
        IPage page = await OpenAsync(screen, user, false);
        await page.Context.GrantPermissionsAsync(["notifications"]);
        await GoToAsync(page, "/Notifications/Settings");
        await WaitUntilLoadedAsync(page);
        await ChooseTabAsync(page, "Push");

        await page.EvaluateAsync("subscription => { window.ftPushSubscribe = async () => subscription; }", new
        {
            endpoint = pushService.Url.ToString(),
            publicKey = browser.PublicKeyText,
            authSecret = browser.AuthSecretText,
            name = "Chrome on Android"
        });

        await Button(page, "Turn on for this device").ClickAsync();
        await Assertions.Expect(Button(page, "Turn off for this device")).ToBeVisibleAsync();
        await page.EvaluateAsync("() => document.querySelectorAll('.mud-snackbar').forEach(x => x.remove())");

        // Act, the tab's underline slides across
        await page.WaitForTimeoutAsync(1000);
        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"push-{screen.Name.ToLowerInvariant()}.png");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Passkeys_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the passkeys docs, one added with Chromium's virtual authenticator
        string username = $"{ScreenshotUser.FirstName}.passkeys.{screen.Name}".ToLowerInvariant();
        SignedInUser user = await RegisterUserAsync(username, firstName: ScreenshotUser.FirstName);
        IPage page = await OpenAsync(screen, user, false);
        await VirtualAuthenticator.AddToAsync(page);
        await GoToAsync(page, "/YourProfile");
        await page.GetByRole(AriaRole.Tab, new PageGetByRoleOptions { Name = "Security" }).ClickAsync();
        await Button(page, "Add a passkey").ClickAsync();
        await Dialog(page).GetByLabel("Name").FillAsync("Work laptop");
        await Dialog(page).GetByLabel("Your password").FillAsync(SignedInUser.DefaultPassword);
        await Button(page, "OK").ClickAsync();
        await Assertions.Expect(page.Locator(".ft-passkeys__row")).ToHaveCountAsync(1);
        await page.EvaluateAsync("() => document.querySelectorAll('.mud-snackbar').forEach(x => x.remove())");

        // Act, the passkeys section in view
        await page.Locator(".ft-passkeys__row").ScrollIntoViewIfNeededAsync();
        await page.WaitForTimeoutAsync(1000);

        string file =
            Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"passkeys-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task YourDataBackup_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the Your data docs, the backup about to be protected with a password
        string username = $"{ScreenshotUser.FirstName}.yourdata.{screen.Name}".ToLowerInvariant();
        SignedInUser user = await RegisterUserAsync(username, firstName: ScreenshotUser.FirstName);
        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/YourData");
        // The backup's own, as the emergency pack further down has the same
        await page.GetByText("Protect with a password", new PageGetByTextOptions { Exact = true }).First.ClickAsync();

        await page.GetByLabel("Password", new PageGetByLabelOptions { Exact = true }).First
            .FillAsync("Placeholder backup password");

        await page.GetByLabel("Confirm password", new PageGetByLabelOptions { Exact = true }).First
            .FillAsync("Placeholder backup password");

        // Act, the backup section in view
        await Button(page, "Download backup").ScrollIntoViewIfNeededAsync();
        await page.WaitForTimeoutAsync(500);

        string file =
            Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"your-data-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task EmergencyPack_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the Your data docs, the pack with two people to contact and where the will is
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.EmergencyPackAsync(user.UserId, DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/YourData");

        // Act, the whole section cut from the full page, so the sticky header isn't over it
        await page.GetByText("Jane Doe", new PageGetByTextOptions { Exact = true }).WaitForAsync();
        await page.WaitForTimeoutAsync(500);
        LocatorBoundingBoxResult box = (await page.Locator(".ft-pack-section").BoundingBoxAsync())!;

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"emergency-pack-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = file,
            FullPage = true,
            Clip = new Clip { X = box.X, Y = box.Y, Width = box.Width, Height = box.Height }
        });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task ApiTokens_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the API tokens docs, one token that expires and can make changes, and one that never expires
        string username = $"{ScreenshotUser.FirstName}.tokens.{screen.Name}".ToLowerInvariant();
        SignedInUser user = await RegisterUserAsync(username, firstName: ScreenshotUser.FirstName);
        ITokensService tokens = ApiFor(user).Get<ITokensService>();

        await tokens.CreateAsync(new CreateToken
        {
            Name = "Balance dashboard", Expiry = TokenExpiry.OneYear, Password = SignedInUser.DefaultPassword,
            CanMakeChanges = true
        }, CancellationToken);

        await tokens.CreateAsync(new CreateToken
        {
            Name = "Spending script", Expiry = TokenExpiry.Never, Password = SignedInUser.DefaultPassword
        }, CancellationToken);

        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/ApiTokens");
        await Assertions.Expect(page.Locator(".ft-tokens__row")).ToHaveCountAsync(2);
        await page.WaitForTimeoutAsync(500);

        string file =
            Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"api-tokens-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task PaydayAllocation_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the payday allocation docs, a payday shared out with one line ticked off
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPaydayAllocationService paydayAllocations = ApiFor(user).Get<IPaydayAllocationService>();

        YourPaydayAllocation saved = await paydayAllocations.SaveAllocationAsync(
            await ScreenshotUser.PaydayAllocationAsync(Scenario, user.Username), CancellationToken);

        Guid rainyDay = saved.Lines.Single(static x => x.Name == ScreenshotUser.RainyDayLine).Id;
        await paydayAllocations.TickLineAsync(rainyDay, new TickPaydayLine { IsDone = true }, CancellationToken);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/PaydayAllocation");
        await page.GetByText(ScreenshotUser.RainyDayLine, new PageGetByTextOptions { Exact = true }).WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"payday-allocation-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task HouseholdPayday_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the payday allocation docs, a couple's pay shared out with one of them paid in
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        ApiSession api = ApiFor(user);
        IHouseholdMemberService household = api.Get<IHouseholdMemberService>();
        IPaydayAllocationService paydayAllocations = api.Get<IPaydayAllocationService>();

        Contracts.HouseholdMember.HouseholdMember self = await household.UpdateOwnIncomeAsync(
            new Contracts.HouseholdMember.UpdateOwnIncome { FollowsPay = false, MonthlyIncome = 2400m }, CancellationToken);

        Contracts.HouseholdMember.HouseholdMember partner = await household.AddHouseholdMemberAsync(new Contracts.HouseholdMember.AddHouseholdMember
        {
            FirstName = ScreenshotUser.Partner.FirstName, LastName = ScreenshotUser.Partner.LastName,
            MonthlyIncome = 2100m
        }, CancellationToken);

        await paydayAllocations.SaveAllocationAsync(
            await ScreenshotUser.HouseholdPaydayAsync(Scenario, user.Username, self.Id, partner.Id),
            CancellationToken);

        await paydayAllocations.TickTransferAsync(self.Id, new TickPaydayLine { IsDone = true }, CancellationToken);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/PaydayAllocation");
        await page.GetByText("Where it needs to go").WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"household-payday-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Forecast_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the cash flow forecast docs, the made up user's pay, bills and budgets ahead
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Forecast");
        await page.Locator(".apexcharts-canvas").WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file =
            Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"forecast-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task YearlyCosts_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the bills and yearly costs docs, a raised price shown and the yearly costs below it
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        await ScreenshotUser.YearlyCostsAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Bills");
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "1 price change" }).ClickAsync();
        await page.Locator(".ft-bill__history").WaitForAsync();
        await page.Locator(".ft-yearly__list").WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"yearly-costs-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task BudgetMoves_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the budgets docs, coffee tagged by the rule, with money moved in from a treats budget
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        ApiSession api = ApiFor(user);

        await api.Get<IRulesService>().ApplyRuleToExistingAsync(Scenario.RuleMappings[ScreenshotUser.RuleName],
            CancellationToken);

        Classification coffeeTag = await api.Get<IClassificationService>()
            .GetAllCustomClassificationsAsync(CancellationToken)
            .SingleAsync(static x => x.Tag == "Coffee", CancellationToken);

        Classification treatsTag = await api.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Treats" }, CancellationToken);

        IBudgetsService budgets = api.Get<IBudgetsService>();

        Budget coffee = await budgets.AddBudgetAsync(new SaveBudget
        {
            Name = "Coffee", TagIds = [coffeeTag.ClassificationId], MonthlyLimit = 30m
        }, CancellationToken);

        Budget treats = await budgets.AddBudgetAsync(new SaveBudget
        {
            Name = "Treats", TagIds = [treatsTag.ClassificationId], MonthlyLimit = 60m
        }, CancellationToken);

        await budgets.MoveMoneyAsync(new MoveBudgetMoney
        {
            FromBudgetId = treats.Id, ToBudgetId = coffee.Id, Amount = 20m, Note = "More coffee than planned"
        }, CancellationToken);

        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Budgets");
        await page.GetByText("Treats to Coffee").WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"budget-moves-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task OneOffBudgets_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the budgets docs, a trip that's running, a project being saved up for and a trip that's over
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await SeedOneOffBudgetsAsync(user);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Budgets");
        await page.GetByText("Trip to Spain").WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"one-off-budgets-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task NeedsAndWants_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the spending insights docs, the spending tagged and grouped as essentials, treats and saving
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IClassificationService tags = ApiFor(user).Get<IClassificationService>();
        Dictionary<string, Classification> groups = new()
        {
            ["Essentials"] = await AddGroupedTagAsync(tags, "Essentials", TagGroup.Need),
            ["Treats"] = await AddGroupedTagAsync(tags, "Treats", TagGroup.Want),
            ["Saving"] = await AddGroupedTagAsync(tags, "Saving", TagGroup.Savings)
        };

        await TagByDescriptionAsync(user, new Dictionary<string, Guid>
        {
            ["Home rent"] = groups["Essentials"].ClassificationId,
            ["Energy supplier"] = groups["Essentials"].ClassificationId,
            ["Broadband"] = groups["Essentials"].ClassificationId,
            ["Supermarket"] = groups["Essentials"].ClassificationId,
            ["Corner shop"] = groups["Essentials"].ClassificationId,
            ["Train tickets"] = groups["Essentials"].ClassificationId,
            ["Coffee house"] = groups["Treats"].ClassificationId,
            ["Noodle bar"] = groups["Treats"].ClassificationId,
            ["Online shop"] = groups["Treats"].ClassificationId,
            ["Streaming service"] = groups["Treats"].ClassificationId,
            ["Move to saver"] = groups["Saving"].ClassificationId
        });

        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Reports/groups");
        await page.GetByText("Month by month").WaitForAsync();
        await page.Locator(".apexcharts-svg").First.WaitForAsync();
        // Long enough for the stacked columns to finish growing in
        await page.WaitForTimeoutAsync(2000);

        string reportFile = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"needs-and-wants-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = reportFile, FullPage = true });

        await GoToAsync(page, "/Classifications");
        await page.GetByText("Essentials").WaitForAsync();
        await page.WaitForTimeoutAsync(300);

        string tagsFile = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"tag-groups-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = tagsFile, FullPage = true });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(File.Exists(reportFile)).IsTrue();
            await Assert.That(File.Exists(tagsFile)).IsTrue();
        }
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Household_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the household docs, the made up user with someone they live with and their income
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);

        await Scenario.Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", user.Username,
            static userId => new HouseholdMember(userId, "Sam", "Example", 2100m)));

        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/HouseholdMembers");
        await WaitUntilLoadedAsync(page);
        await page.GetByText("Sam Example").WaitForAsync();

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"household-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task HealthTiles_AreCaptured(ScreenSize screen)
    {
        // Arrange, for the spending insights docs, the seeded history's month just ended
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/");
        ILocator tiles = page.Locator(".ft-section", new PageLocatorOptions { Has = page.GetByText("Savings rate") });
        await tiles.WaitForAsync();
        // Long enough for the lines to draw
        await page.WaitForTimeoutAsync(1500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"health-tiles-{screen.Name.ToLowerInvariant()}.png");

        await tiles.ScreenshotAsync(new LocatorScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task TrendsAndCompare_AreCaptured(ScreenSize screen)
    {
        // Arrange, for the spending insights docs, the seeded history's categories
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Reports/trends");
        await page.GetByText("against average").First.WaitForAsync();
        await page.Locator(".apexcharts-svg").First.WaitForAsync();
        // Long enough for the bars to finish growing in
        await page.WaitForTimeoutAsync(2000);

        string trendsFile = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"spending-trends-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = trendsFile, FullPage = true });

        await GoToAsync(page, "/Reports/compare");
        await page.GetByText("Total").First.WaitForAsync();
        await page.WaitForTimeoutAsync(300);

        string compareFile = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"spending-compare-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = compareFile, FullPage = true });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(File.Exists(trendsFile)).IsTrue();
            await Assert.That(File.Exists(compareFile)).IsTrue();
        }
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Places_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the spending insights docs, the seeded history's shops
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Reports/places");
        await page.GetByText("What your bank calls it").WaitForAsync();
        await page.Locator(".apexcharts-svg").First.WaitForAsync();
        // Long enough for the bars to finish growing in
        await page.WaitForTimeoutAsync(2000);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"places-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Inflation_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the spending insights docs, the seeded months against the same months a year earlier
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        await ScreenshotUser.LastYearAsync(Scenario, NowFor(user));
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Reports/inflation");
        await page.GetByText("not a price index").First.WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"inflation-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task LookingAhead_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the net worth docs, a home with its mortgage and a pension paid into from pay
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        await ScreenshotUser.LookingAheadAsync(Scenario, user.Username, now, DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/NetWorth/ahead");
        await page.Locator(".apexcharts-canvas").WaitForAsync();

        // The lines draw in from the left
        await page.WaitForTimeoutAsync(2500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"looking-ahead-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task DebtPayoffPlan_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the payoff plan docs, three debts and a plan with £150 more a month
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        await ScreenshotUser.DebtsAsync(Scenario, user.Username, now, DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Debts");
        await page.GetByText("In the order they're paid off").WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"debt-payoff-plan-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task AssetRunningCosts_AreCaptured(ScreenSize screen)
    {
        // Arrange, for the assets docs, a car with fuel, a repair and its insurance bill
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        Guid carId = await ScreenshotUser.CarAsync(Scenario, user.Username, now, DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, $"/Assets/{carId}");
        await page.GetByText("Since you got it").First.WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"asset-running-costs-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Renewals_AreCaptured(ScreenSize screen)
    {
        // Arrange, for the renewals docs, car insurance due soon and the rest later
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        await ScreenshotUser.RenewalsAsync(Scenario, user.Username, now, DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Renewals");
        await page.GetByText("Coming up").First.WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"renewals-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task SpendingCalendar_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the spending insights docs, the seeded history's last three months
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);
        DateOnly from = new DateOnly(now.Year, now.Month, 1).AddMonths(-2);

        // Act
        await GoToAsync(page, $"/Reports/calendar#from={from:yyyy-MM-dd}");
        await page.Locator(".heatmap__month").First.WaitForAsync();

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"spending-calendar-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Import_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the import docs, a made up CSV of the months before the bank's history starts
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        DateOnly start = DateOnly.FromDateTime(now).AddMonths(-8);

        string csv = string.Join('\n',
        [
            "Date,Description,Amount,Balance",
            Line(start, "SALARY EXAMPLE LTD", "2150.00", "2410.00"),
            Line(start.AddDays(1), "RENT", "-850.00", "1560.00"),
            Line(start.AddDays(2), "CORNER GROCER", "-46.20", "1513.80"),
            Line(start.AddDays(3), "BUS FARE", "-2.80", "1511.00"),
            Line(start.AddDays(5), "COFFEE SHOP", "-3.40", "1507.60"),
            Line(start.AddDays(6), "BROADBAND CO", "-29.50", "1478.10"),
            Line(start.AddDays(8), "CORNER GROCER", "-38.75", "1439.35")
        ]);

        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/YourData");
        await WaitUntilInteractiveAsync(page);
        await ChooseOptionAsync(page, page.Locator(".ft-your-data__import"), "Account", "Everyday account");

        // Act
        await page.Locator("input[type=file]").Last.SetInputFilesAsync(new FilePayload
        {
            Name = "statement.csv", MimeType = "text/csv", Buffer = Encoding.UTF8.GetBytes(csv)
        });

        await page.GetByText("Import into", new PageGetByTextOptions { Exact = false }).WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"import-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task MovingFromAnotherApp_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the moving docs, a made up YNAB export of the months before the bank's history starts
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        DateOnly start = DateOnly.FromDateTime(now).AddMonths(-8);

        string month = now.ToString("MMM yyyy", CultureInfo.InvariantCulture);

        string register = string.Join('\n',
        [
            "Account,Flag,Date,Payee,Category Group/Category,Category Group,Category,Memo,Outflow,Inflow,Cleared",
            YnabLine("Everyday account", start, "Corner Grocer", "Food", "Weekly shop", 46.20m),
            YnabLine("Everyday account", start.AddDays(1), "Bus Fare", "Getting around", "Buses", 2.80m),
            YnabLine("Everyday account", start.AddDays(3), "Coffee Shop", "Fun", "Coffees", 3.40m),
            YnabLine("Old account", start.AddDays(4), "Cinema", "Fun", "Films", 12.50m)
        ]);

        string plan = string.Join('\n',
        [
            "Month,Category Group/Category,Category Group,Category,Assigned,Activity,Available",
            $"{month},Food: Weekly shop,Food,Weekly shop,£220.00,£0.00,£220.00",
            $"{month},Fun: Coffees,Fun,Coffees,£25.00,£0.00,£25.00"
        ]);

        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/YourData");
        await WaitUntilInteractiveAsync(page);

        // Act
        await page.Locator("input[type=file]").First.SetInputFilesAsync(
        [
            new FilePayload { Name = "Register.csv", MimeType = "text/csv", Buffer = Encoding.UTF8.GetBytes(register) },
            new FilePayload { Name = "Plan.csv", MimeType = "text/csv", Buffer = Encoding.UTF8.GetBytes(plan) }
        ]);

        await page.GetByText("Move from YNAB").WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"moving-between-apps-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task MovingToAnotherApp_IsCaptured(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/YourData");
        await WaitUntilInteractiveAsync(page);

        ILocator section = page.Locator(".ft-section")
            .Filter(new LocatorFilterOptions { HasText = "Move to another app" });

        // Act
        await ChooseOptionAsync(page, section, "App", "Actual Budget");
        await section.GetByText("What goes").WaitForAsync();

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"moving-to-another-app-{screen.Name.ToLowerInvariant()}.png");

        await section.ScreenshotAsync(new LocatorScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    /// <summary>
    /// A line of the made up YNAB register, spent under a category.
    /// </summary>
    private static string YnabLine(string account, DateOnly day, string payee, string group, string category,
        decimal spent) =>
        $"{account},,{day:yyyy-MM-dd},{payee},{group}: {category},{group},{category},,£{spent},£0.00,Cleared";

    /// <summary>
    /// A line of the made up CSV, its day as the ISO format so nothing has to be guessed.
    /// </summary>
    private static string Line(DateOnly day, string description, string amount, string balance) =>
        $"{day:yyyy-MM-dd},{description},{amount},{balance}";

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Documents_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the documents docs, the last three online shops, two still covered and one kept for its chat
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        DateTime now = NowFor(user);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);
        List<(Guid Id, DateTime OccurredAt)> shops = await LatestAsync(user, "Online shop", 3);
        ApiSession api = ApiFor(user);
        IDocumentsService documents = api.Get<IDocumentsService>();
        ITransactionsService transactions = api.Get<ITransactionsService>();
        DateOnly today = DateOnly.FromDateTime(now);

        await transactions.ChangePurchaseDatesAsync(shops[0].Id,
            new ChangePurchaseDates { ReturnBy = today.AddDays(12) }, CancellationToken);

        await AddPdfAsync(documents, shops[0].Id, DocumentKind.Receipt, "order confirmation.pdf");

        await transactions.ChangePurchaseDatesAsync(shops[1].Id,
            new ChangePurchaseDates { WarrantyUntil = today.AddYears(2) }, CancellationToken);

        await AddPdfAsync(documents, shops[1].Id, DocumentKind.Receipt, "receipt.pdf");
        await AddPdfAsync(documents, shops[1].Id, DocumentKind.Warranty, "warranty card.pdf");

        await AddPdfAsync(documents, shops[2].Id, DocumentKind.Support, "support chat.pdf");
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/Documents");
        await page.GetByText("Still covered", new PageGetByTextOptions { Exact = true }).WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"documents-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task MonthlyReview_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the monthly review docs, the month just ended
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/MonthlyReview");
        await page.Locator(".ft-review__pair").First.WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"monthly-review-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file, FullPage = true });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task YearInReview_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the monthly review docs, the year so far
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);

        // Act
        await GoToAsync(page, "/YearInReview");
        await page.Locator(".ft-year-review__pair").First.WaitForAsync();
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"year-in-review-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    /// <summary>
    /// Links <paramref name="user"/> with a partner, who accepts, and shares the bills account with them.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="screen">The screen, which tells each run's partner apart, as usernames are unique.</param>
    /// <returns>The link.</returns>
    /// <summary>
    /// Adds a tag in <paramref name="group"/>.
    /// </summary>
    private async Task<Classification> AddGroupedTagAsync(IClassificationService tags, string name, TagGroup group)
    {
        Classification tag = await tags.AddCustomClassificationAsync(new AddClassifications { Tag = name },
            CancellationToken);

        return await tags.ChangeTagGroupAsync(tag.ClassificationId, new ChangeTagGroup { Group = group },
            CancellationToken);
    }

    /// <summary>
    /// Tags each of the user's transactions whose description starts with one of <paramref name="tagIds"/>' keys.
    /// </summary>
    /// <summary>
    /// The user's latest <paramref name="count"/> transactions described <paramref name="description"/>, newest first.
    /// </summary>
    private async Task<List<(Guid Id, DateTime OccurredAt)>> LatestAsync(SignedInUser user, string description,
        int count)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid userId = Scenario.UserMappings[user.Username];

        // Descriptions are encrypted, so they're matched once read
        List<BankTransaction> transactions = await context.BankTransactions.Where(x => x.UserId == userId)
            .ToListAsync(CancellationToken);

        return transactions.Where(x => x.Description == description)
            .OrderByDescending(static x => x.OccurredAt)
            .Take(count)
            .Select(static x => (x.Id, x.OccurredAt))
            .ToList();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task Search_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the search docs, the made up user's gym found by name, and its payments
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search" })
            .Locator("visible=true").ClickAsync();

        await page.GetByRole(AriaRole.Combobox, new PageGetByRoleOptions { Name = "Search" }).FillAsync("gym");

        await page.GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions { HasText = "matching \"gym\"" })
            .Or(page.GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions
            {
                HasText = "Search transactions for \"gym\""
            }))
            .WaitForAsync();

        await page.WaitForTimeoutAsync(500);

        string file =
            Path.Combine(RepositoryFolder.Root(), ImagesFolder, $"search-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(DesktopAndPhone))]
    public async Task DashboardEditor_IsCaptured(ScreenSize screen)
    {
        // Arrange, for the dashboard docs, the made up user's editor with net worth switched off
        SignedInUser user = await RegisterUserAsync(firstName: ScreenshotUser.FirstName);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, NowFor(user), DbContextFactory);
        IPage page = await OpenAsync(screen, user, false);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act
        await Button(page, "Edit dashboard").ClickAsync();
        await page.GetByLabel("Show Net worth", new PageGetByLabelOptions { Exact = true }).UncheckAsync();
        await page.Locator(".mud-dialog-content").EvaluateAsync("element => element.scrollTop = 0");
        await page.WaitForTimeoutAsync(500);

        string file = Path.Combine(RepositoryFolder.Root(), ImagesFolder,
            $"dashboard-editor-{screen.Name.ToLowerInvariant()}.png");

        await page.ScreenshotAsync(new PageScreenshotOptions { Path = file });

        // Assert
        await Assert.That(File.Exists(file)).IsTrue();
    }

    /// <summary>
    /// Adds a monthly budget and one-off budgets running, still to start and ended, over the user's eating out and
    /// online shopping.
    /// </summary>
    private async Task SeedOneOffBudgetsAsync(SignedInUser user)
    {
        DateTime now = NowFor(user);
        DateOnly today = DateOnly.FromDateTime(now);
        await ScreenshotUser.SeedAsync(Scenario, user.Username, now, DbContextFactory);

        ApiSession api = ApiFor(user);
        IClassificationService tags = api.Get<IClassificationService>();

        Classification food = await tags.AddCustomClassificationAsync(new AddClassifications { Tag = "Food shop" },
            CancellationToken);

        Classification trips = await tags.AddCustomClassificationAsync(new AddClassifications { Tag = "Trips" },
            CancellationToken);

        Classification home = await tags.AddCustomClassificationAsync(new AddClassifications { Tag = "Home" },
            CancellationToken);

        await TagByDescriptionAsync(user, new Dictionary<string, Guid>
        {
            ["Supermarket"] = food.ClassificationId,
            ["Noodle bar"] = trips.ClassificationId,
            ["Online shop"] = trips.ClassificationId
        });

        IBudgetsService budgets = api.Get<IBudgetsService>();

        await budgets.AddBudgetAsync(new SaveBudget
        {
            Name = "Groceries", TagIds = [food.ClassificationId], MonthlyLimit = 320m
        }, CancellationToken);

        await budgets.AddBudgetAsync(new SaveBudget
        {
            Name = "Trip to Spain",
            TagIds = [trips.ClassificationId],
            OneOff = new OneOffBudget
            {
                StartsOn = today.AddDays(-5), EndsOn = today.AddDays(8), CountsFrom = today.AddDays(-20), Total = 400m,
                KeepsOutOfMonthly = true
            }
        }, CancellationToken);

        await budgets.AddBudgetAsync(new SaveBudget
        {
            Name = "New kitchen",
            TagIds = [home.ClassificationId],
            CreateSavingsGoal = true,
            OneOff = new OneOffBudget
            {
                StartsOn = today.AddMonths(6), EndsOn = today.AddMonths(8), Total = 3000m
            }
        }, CancellationToken);

        DateOnly lastMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);

        await budgets.AddBudgetAsync(new SaveBudget
        {
            Name = "Weekend away",
            TagIds = [trips.ClassificationId],
            OneOff = new OneOffBudget { StartsOn = lastMonth, EndsOn = lastMonth.AddDays(9), Total = 60m }
        }, CancellationToken);
    }

    /// <summary>
    /// Adds a one line PDF called <paramref name="fileName"/> to the transaction.
    /// </summary>
    private async Task AddPdfAsync(IDocumentsService documents, Guid transactionId, DocumentKind kind,
        string fileName)
    {
        using MemoryStream pdf = new("%PDF-1.4\n%%EOF\n"u8.ToArray());
        await documents.AddDocumentAsync(transactionId, kind, fileName, pdf, CancellationToken);
    }

    private async Task TagByDescriptionAsync(SignedInUser user, Dictionary<string, Guid> tagIds)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid userId = Scenario.UserMappings[user.Username];

        List<CustomClassification> tags = await context.CustomClassifications.Where(x => x.UserId == userId)
            .ToListAsync(CancellationToken);

        List<BankTransaction> transactions = await context.BankTransactions.Where(x => x.UserId == userId)
            .ToListAsync(CancellationToken);

        foreach (BankTransaction transaction in transactions)
        {
            string? match = tagIds.Keys.FirstOrDefault(x =>
                transaction.Description.StartsWith(x, StringComparison.Ordinal));

            if (match is not null)
            {
                transaction.Classify(tags.Single(x => x.Id == tagIds[match]), userId);
            }
        }

        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task<Guid> ShareWithAPartnerAsync(SignedInUser user, ScreenSize screen)
    {
        Bogus.Person person = ScreenshotUser.Partner;
        string username = $"{person.FirstName}.{person.LastName}".ToLowerInvariant();

        if (screen != ScreenSize.Desktop)
        {
            username = $"{username}.{screen.Name}".ToLowerInvariant();
        }

        SignedInUser partner = await RegisterUserAsync(username, firstName: person.FirstName,
            lastName: person.LastName);

        ISharingService sharing = ApiFor(user).Get<ISharingService>();

        InviteOutcome invite = await sharing.InviteAsync(new InviteToShare { Who = partner.Username },
            CancellationToken);

        Guid linkId = invite.Link!.Id;
        await ApiFor(partner).Get<ISharingService>().AcceptAsync(linkId, CancellationToken);

        AccountShareChoice billsAccount = new()
        {
            AccountId = Scenario.AccountMappings[ScreenshotUser.BillsAccount],
            Mode = ShareMode.AllowChanges
        };

        await sharing.ChangeAccountSharesAsync(linkId, new ChangeAccountShares { Accounts = [billsAccount] },
            CancellationToken);

        return linkId;
    }
}
