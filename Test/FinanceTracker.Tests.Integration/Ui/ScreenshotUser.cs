using System.Text;
using Bogus;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.EmergencyPacks;
using FinanceTracker.Domain.NetWorth;
using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Six months of an everyday life for the README's screenshots, see <see cref="ScreenshotTests"/>. Two banks with two
/// accounts each, pay, rent, bills, shopping and a monthly move to savings, a tag and a rule, with each day's balances
/// so net worth draws a line. Every name and amount is made up, and the same every run.
/// </summary>
public static class ScreenshotUser
{
    /// <summary>
    /// The name the dashboard greets them by, made up by Bogus. Seeded, so it's the same every run.
    /// </summary>
    public static string FirstName { get; } = new Faker("en_GB") { Random = new Randomizer(17) }.Name.FirstName();

    /// <summary>
    /// The partner they share with, made up by Bogus like <see cref="FirstName"/>.
    /// </summary>
    public static Person Partner { get; } = new Faker("en_GB") { Random = new Randomizer(29) }.Person;

    /// <summary>
    /// The rule, by its scenario name in <see cref="TestingScenario.RuleMappings"/>.
    /// </summary>
    public const string RuleName = "Coffee is eating out";

    /// <summary>
    /// The account shared with a partner, by its scenario name in <see cref="TestingScenario.AccountMappings"/>.
    /// </summary>
    public const string BillsAccount = "Bills account";

    /// <summary>
    /// The payday allocation's line moving money to the saver, which the screenshot ticks off.
    /// </summary>
    public const string RainyDayLine = "Rainy day fund";

    /// <summary>
    /// The monthly bill whose price went up, see <see cref="YearlyCostsAsync"/>.
    /// </summary>
    public const string RaisedBill = "Broadband";

    private const string Current = "Everyday account";
    private const string Savings = "Rainy day saver";
    private const string HolidaySaver = "Holiday saver";
    private const string FirstBank = "Northgate Bank";
    private const string SecondBank = "Harbour Building Society";
    private const decimal BillsAccountBalance = 640.10m;
    private const decimal HolidaySaverBalance = 1275.50m;
    private const int Days = 180;
    private const decimal CurrentBalance = 1850.25m;
    private const decimal SavingsBalance = 4200m;
    private const decimal ToSavingsEachMonth = 300m;
    private const string ToSavings = "Move to saver";
    private const string FromCurrent = "From everyday";

    /// <summary>
    /// The bills, each paid monthly on its day.
    /// </summary>
    private static readonly (string Name, decimal Amount, int Day, string Category)[] Bills =
    [
        ("Energy supplier", 86.40m, 5, "Bills"),
        ("Broadband", 32m, 10, "Bills"),
        ("Streaming service", 10.99m, 12, "Entertainment"),
        ("Gym membership", 30m, 15, "Health")
    ];

    /// <summary>
    /// Gives <paramref name="username"/>, already in <paramref name="scenario"/>, the six months up to
    /// <paramref name="now"/>, in UTC.
    /// </summary>
    /// <param name="scenario">The scenario the user is in.</param>
    /// <param name="username">The user.</param>
    /// <param name="now">The user's now, in UTC.</param>
    /// <param name="dbContextFactory">Saves the balance history, which has no scenario of its own.</param>
    public static async Task SeedAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        DateOnly today = DateOnly.FromDateTime(now);
        DateOnly start = today.AddDays(-Days);

        await scenario.Do(s => s.BankConnectionScenario.WithConnection(FirstBank, username, userId =>
                Connection(userId, FirstBank, "N", "#1f6f5c", now)))
            .Do(s => s.BankConnectionScenario.WithConnection(SecondBank, username, userId =>
                Connection(userId, SecondBank, "H", "#2b4c8c", now)))
            .Do(s => s.BankAccountScenario.WithAccount(Current, FirstBank, (userId, connectionId) =>
                new BankAccount(userId, connectionId, $"acc-{Guid.NewGuid():N}", "TRANSACTION", Current, "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount(Savings, FirstBank, (userId, connectionId) =>
                new BankAccount(userId, connectionId, $"acc-{Guid.NewGuid():N}", "SAVINGS", Savings, "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount(BillsAccount, SecondBank, (userId, connectionId) =>
                new BankAccount(userId, connectionId, $"acc-{Guid.NewGuid():N}", "TRANSACTION", BillsAccount, "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount(HolidaySaver, SecondBank, (userId, connectionId) =>
                new BankAccount(userId, connectionId, $"acc-{Guid.NewGuid():N}", "SAVINGS", HolidaySaver, "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance(Current, Balance(CurrentBalance, now)))
            .Do(s => s.BankAccountScenario.WithBalance(Savings, Balance(SavingsBalance, now)))
            .Do(s => s.BankAccountScenario.WithBalance(BillsAccount, Balance(BillsAccountBalance, now)))
            .Do(s => s.BankAccountScenario.WithBalance(HolidaySaver, Balance(HolidaySaverBalance, now)));

        // The same every run, so the screenshots only change when the app does
        Random random = new(17);
        List<TransactionDetails> currentSpending = [];
        List<TransactionDetails> savingsIncome = [];

        for (DateOnly day = start; day < today; day = day.AddDays(1))
        {
            AddEverydayTransactions(day, random, currentSpending);

            if (day.Day == 1)
            {
                savingsIncome.Add(Details("Interest", Money(random, 6m, 9m), day, "Income"));
            }
        }

        await scenario.Do(s => s.TransactionScenario.WithTransactions(Current, currentSpending))
            .Do(s => s.TransactionScenario.WithTransactions(Savings, savingsIncome));

        List<TransactionDetails> named = [];
        named.AddRange(await AddBillsAsync(scenario, username, start, today));
        named.AddRange(await AddMovesToSavingsAsync(scenario, start, today));

        Dictionary<string, List<TransactionDetails>> byAccount = new()
        {
            [Current] = [.. currentSpending, .. named.Where(static x => x.Description != FromCurrent)],
            [Savings] = [.. savingsIncome, .. named.Where(static x => x.Description == FromCurrent)],
            [BillsAccount] = [],
            [HolidaySaver] = []
        };
        await AddBalanceHistoryAsync(scenario, username, start, today, now, byAccount, dbContextFactory);
        await AddCoffeeRuleAsync(scenario, username, dbContextFactory);
    }

    /// <summary>
    /// Costs that come round yearly. Car insurance paid yearly, last paid a year ago, with a goal saving for its
    /// renewal, and a TV licence on the
    /// calendar with an amount. Broadband's price went up from £29.50 to £32.00 four months ago.
    /// </summary>
    /// <param name="scenario">The scenario the user is in, already seeded by <see cref="SeedAsync"/>.</param>
    /// <param name="username">The user.</param>
    /// <param name="now">The user's now.</param>
    /// <param name="dbContextFactory">Makes the context the goal is linked and the price change kept through.</param>
    public static async Task YearlyCostsAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        const string insurance = "Car insurance";
        const string lastYear = "Car insurance last year";
        DateOnly today = DateOnly.FromDateTime(now);
        DateOnly paidOn = today.AddDays(110).AddYears(-1);

        await scenario.Do(s => s.BillScenario.WithBill(insurance, username, Current, (userId, accountId) =>
                new Bill(userId, accountId, insurance, "MOTOR INSURER", BillFrequency.Yearly, 640m, paidOn,
                    BillSource.Manual)))
            .Do(s => s.TransactionScenario.WithTransaction(lastYear, Current,
                Details("MOTOR INSURER", -640m, paidOn, "Bills")))
            .Do(s => s.TransactionScenario.WithBillPayment(lastYear, insurance))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal(insurance, username, userId =>
                new SavingsGoal(userId, insurance, 120m, 0m, 640m, null)))
            .Do(s => s.CalendarEventScenario.WithEvent("TV licence", username, userId =>
            {
                CalendarEvent licence = new(userId, "TV licence", today.AddDays(60), EventRecurrence.Yearly);
                licence.SetSavingsTarget(174.50m);
                return licence;
            }));

        await using FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync();
        Guid insuranceId = scenario.BillMappings[insurance];
        Guid raisedId = scenario.BillMappings[RaisedBill];
        Guid goalId = scenario.SavingsGoalMappings[insurance];
        Bill insuranceBill = await context.Bills.SingleAsync(x => x.Id == insuranceId);
        insuranceBill.LinkSavingsGoal(await context.SavingsGoals.SingleAsync(x => x.Id == goalId), today);
        Bill raised = await context.Bills.SingleAsync(x => x.Id == raisedId);
        raised.RebuildPriceHistory([new BillPriceChange(today.AddMonths(-4), 29.50m, 32m, FromPastPayments: true)]);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Two people to contact and where the will is, for the emergency pack on Your data.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <param name="dbContextFactory">Makes the context the pack is saved through.</param>
    public static async Task EmergencyPackAsync(Guid userId,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        await using FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync();
        EmergencyPack pack = new(userId);
        pack.ChangeNotes("The will is with Example Solicitors. The spare house keys are with the neighbours.");

        pack.ReplaceContacts(
        [
            new PackContact("Jane Doe", "Solicitor", "01234 567890", "jane@example.test"),
            new PackContact("Sam Smith", "Executor", "07700 900000", null)
        ]);

        context.EmergencyPacks.Add(pack);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The car, with its insurance paid by its bill and due soon, its MOT and service, and a passport and a mortgage
    /// deal further off.
    /// </summary>
    /// <param name="scenario">The scenario the user is in.</param>
    /// <param name="username">The user.</param>
    /// <param name="now">The time the screenshot is for.</param>
    /// <param name="dbContextFactory">Makes the context the renewals are saved through.</param>
    public static async Task RenewalsAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        Guid carId = await CarAsync(scenario, username, now, dbContextFactory);
        DateOnly today = DateOnly.FromDateTime(now);
        Guid userId = scenario.UserMappings[username];

        await using FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync();
        Asset car = await context.Assets.SingleAsync(x => x.Id == carId);
        Bill cover = await context.Bills.SingleAsync(x => x.Id == scenario.BillMappings["Car cover"]);

        Renewal insurance = new(userId, "Car insurance", RenewalKind.Insurance, today.AddDays(18));
        insurance.Describe("Example Insurer", "POL-0000", "Both drivers named");
        insurance.PaidBy(cover);
        insurance.For(car);

        Renewal mot = new(userId, "MOT", RenewalKind.Mot, today.AddMonths(5));
        mot.Describe("Example Garage", null, null);
        mot.For(car);

        Renewal service = new(userId, "Car service", RenewalKind.Service, today.AddMonths(5).AddDays(7));
        service.Describe("Example Garage", null, null);
        service.For(car);

        Renewal mortgage = new(userId, "Mortgage deal", RenewalKind.Mortgage, today.AddMonths(14));
        mortgage.Describe("Example Bank", null, "Five year fix");
        mortgage.Schedule(today.AddMonths(14), 60, 120);

        Renewal passport = new(userId, "Passport", RenewalKind.Passport, today.AddYears(6));
        passport.Schedule(today.AddYears(6), 120, 180);

        context.Renewals.AddRange(insurance, mot, service, mortgage, passport);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// A car and what it's cost to own over the six months <see cref="SeedAsync"/> gives. Fuel twice a month, a
    /// repair, and a monthly insurance bill that's a running cost of it. Its value fell a little since it was bought.
    /// </summary>
    /// <param name="scenario">The scenario the user is in, already seeded by <see cref="SeedAsync"/>.</param>
    /// <param name="username">The user.</param>
    /// <param name="now">The user's now, in UTC.</param>
    /// <param name="dbContextFactory">Makes the context the car is added and its costs linked through.</param>
    /// <returns>The car's id.</returns>
    public static async Task<Guid> CarAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        const string insurance = "Car cover";
        DateOnly today = DateOnly.FromDateTime(now);
        DateOnly start = today.AddDays(-Days);

        // The same every run, so the screenshots only change when the app does
        Random random = new(31);
        List<TransactionDetails> costs = [];

        for (DateOnly day = start; day < today; day = day.AddDays(14))
        {
            costs.Add(Details("FUEL STATION", -Money(random, 52m, 68m), day, "Transport"));
        }

        costs.Add(Details("GARAGE SERVICES", -285m, start.AddDays(70), "Transport"));
        List<string> insurancePayments = [];
        DateOnly firstDue = new DateOnly(start.Year, start.Month, 1).AddMonths(1);

        await scenario.Do(s => s.BillScenario.WithBill(insurance, username, Current, (userId, accountId) =>
            new Bill(userId, accountId, insurance, "MOTOR COVER", BillFrequency.Monthly, 42m, firstDue,
                BillSource.Manual)));

        for (DateOnly due = firstDue; due < today; due = due.AddMonths(1))
        {
            string name = $"{insurance} {due:yyyy-MM}";
            DateOnly paidOn = due;
            insurancePayments.Add(name);

            await scenario.Do(s => s.TransactionScenario.WithTransaction(name, Current,
                    Details("MOTOR COVER", -42m, paidOn, "Bills")))
                .Do(s => s.TransactionScenario.WithBillPayment(name, insurance));
        }

        await scenario.Do(s => s.TransactionScenario.WithTransactions(Current, costs));

        await using FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync();
        Guid userId = scenario.UserMappings[username];
        Asset car = new(userId, "Car", AssetKind.Vehicle, 9_500m, start.AddDays(-400), null);
        car.SetValue(new DateOnly(today.Year, today.Month, 1).AddMonths(-2), 8_700m);
        car.ChangeOwnedSince(start.AddDays(-400));
        context.Assets.Add(car);

        List<string> descriptions = ["FUEL STATION", "GARAGE SERVICES"];

        List<BankTransaction> marked = await context.BankTransactions
            .Where(x => x.UserId == userId)
            .ToListAsync();

        foreach (BankTransaction transaction in marked.Where(x => descriptions.Contains(x.Description)))
        {
            transaction.PayIntoAsset(car, userId, now, kind: AssetLinkKind.Cost);
        }

        Guid billId = scenario.BillMappings[insurance];
        Bill bill = await context.Bills.SingleAsync(x => x.Id == billId);
        bill.CostOf(car);
        await context.SaveChangesAsync();

        return car.Id;
    }

    /// <summary>
    /// A credit card, a car loan and a small personal loan started today, and a saved payoff plan putting £150 more a
    /// month on them highest rate first.
    /// </summary>
    /// <param name="scenario">The scenario the user is in, already seeded by <see cref="SeedAsync"/>.</param>
    /// <param name="username">The user.</param>
    /// <param name="now">The user's now, in UTC.</param>
    /// <param name="dbContextFactory">Makes the context the debts and plan are added through.</param>
    public static async Task DebtsAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        DateOnly today = DateOnly.FromDateTime(now);
        Guid userId = scenario.UserMappings[username];

        await using FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync();
        Debt card = new(userId, "Credit card", "Example Card Co", 3_200m, today, 22.9m, 90m);
        Debt car = new(userId, "Car loan", "Example Motor Finance", 7_800m, today, 6.9m, 220m);
        Debt personal = new(userId, "Personal loan", "Example Bank", 1_400m, today, 9.9m, 75m);
        context.Debts.AddRange(card, car, personal);

        DebtPayoffSettings plan = new(userId);
        plan.Change(PayoffStrategy.Avalanche, 150m, includeMortgages: false);
        context.DebtPayoffSettings.Add(plan);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// A home with a mortgage on it, a workplace pension paid into from pay each month, and projection settings to
    /// look ahead with. Born in March 1990, looking ahead to 67, pensions growing at 5% a year.
    /// </summary>
    /// <param name="scenario">The scenario the user is in, already seeded by <see cref="SeedAsync"/>.</param>
    /// <param name="username">The user.</param>
    /// <param name="now">The user's now, in UTC.</param>
    /// <param name="dbContextFactory">Makes the context the assets, mortgage and settings are added through.</param>
    public static async Task LookingAheadAsync(TestingScenario scenario, string username, DateTime now,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        DateOnly today = DateOnly.FromDateTime(now);
        Guid userId = scenario.UserMappings[username];

        await using FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync();
        Asset home = new(userId, "Home", AssetKind.Property, 285_000m, today.AddYears(-3), null);
        Asset pension = new(userId, "Workplace pension", AssetKind.Pension, 42_000m, today.AddMonths(-1), null);
        pension.ChangeAddedEachMonth(350m);
        context.Assets.AddRange(home, pension);

        Debt mortgage = new(userId, "Mortgage", "Example Lender", 190_000m, today, 4.5m, 1_050m);
        mortgage.MakeMortgage(today.AddYears(2), home);
        context.Debts.Add(mortgage);

        ProjectionSettings settings = new(userId);
        settings.ChangeAges(new DateOnly(1990, 3, 1), 67);
        settings.ChangeGrowth(2, ProjectionGrowthRates.FollowingInflation with { Pension = 5 });
        settings.ChangeGoal(new ProjectionGoal(500_000m, 60, LeavesHomeOut: false));

        settings.ChangeWithdrawals(
            [new ProjectionWithdrawal("Tax-free cash", 30_000m, 57, AssetKind.Pension, IsKeptAsCash: true)]);

        context.ProjectionSettings.Add(settings);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The year before the six months <see cref="SeedAsync"/> gives, for the inflation tab to compare with. The same
    /// everyday spending a little cheaper, and the bills' payments before they were set up, at last year's prices.
    /// </summary>
    /// <param name="scenario">The scenario the user is in, already seeded by <see cref="SeedAsync"/>.</param>
    /// <param name="now">The user's now, in UTC.</param>
    public static async Task LastYearAsync(TestingScenario scenario, DateTime now)
    {
        DateOnly start = DateOnly.FromDateTime(now).AddDays(-Days);
        DateOnly from = start.AddYears(-1);

        // Another seed, so last year isn't this year's amounts over again
        Random random = new(23);
        List<TransactionDetails> transactions = [];

        for (DateOnly day = from; day < start; day = day.AddDays(1))
        {
            AddEverydayTransactions(day, random, transactions);
        }

        transactions = transactions
            .Select(static x => x.Amount < 0 ? x with { Amount = Math.Round(x.Amount * 0.95m, 2) } : x)
            .ToList();

        foreach ((string name, decimal amount, int dueDay, string category) in Bills)
        {
            decimal lastYearsPrice = LastYearsPrice(name, amount);

            for (DateOnly due = FirstOnDay(from, dueDay); due < start; due = due.AddMonths(1))
            {
                transactions.Add(Details(name, -lastYearsPrice, due, category));
            }
        }

        await scenario.Do(s => s.TransactionScenario.WithTransactions(Current, transactions));
    }

    /// <summary>
    /// A bill's price a year earlier. Broadband before its rise, energy and streaming a little cheaper, the gym the
    /// same.
    /// </summary>
    /// <param name="name">The bill.</param>
    /// <param name="amount">Its price now.</param>
    private static decimal LastYearsPrice(string name, decimal amount) => name switch
    {
        RaisedBill => 29.50m,
        "Energy supplier" => 81.20m,
        "Streaming service" => 9.99m,
        _ => amount
    };

    /// <summary>
    /// A holiday goal saved in the holiday saver, and a payday allocation sharing out £2,200 moved into the everyday
    /// account. Its lines are the bills, rent, the rainy day fund, the holiday, a pension top-up and what's left.
    /// </summary>
    /// <param name="scenario">The scenario the user is in, already seeded by <see cref="SeedAsync"/>.</param>
    /// <param name="username">The user.</param>
    /// <returns>The allocation, to save as the user.</returns>
    public static async Task<SavePaydayAllocation> PaydayAllocationAsync(TestingScenario scenario, string username)
    {
        const string holiday = "Holiday";

        await scenario.Do(s => s.SavingsGoalScenario.WithSavingsGoal(holiday, username, userId =>
            new SavingsGoal(userId, holiday, HolidaySaverBalance, 150m, 2500m, null)));

        return new SavePaydayAllocation
        {
            AccountId = scenario.AccountMappings[Current],
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 2200m,
            Lines =
            [
                new PaydayAllocationLine { Kind = AllocationLineKind.Bills },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Rent", Amount = AllocationAmount.Fixed,
                    Value = 950m
                },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = RainyDayLine, Amount = AllocationAmount.Fixed,
                    Value = ToSavingsEachMonth, Destination = AllocationDestination.Account,
                    DestinationAccountId = scenario.AccountMappings[Savings]
                },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.SavingsGoal, TargetId = scenario.SavingsGoalMappings[holiday],
                    Destination = AllocationDestination.Account,
                    DestinationAccountId = scenario.AccountMappings[HolidaySaver]
                },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Pension top-up", Amount = AllocationAmount.Percent,
                    Value = 5m, Destination = AllocationDestination.OffFinTrack
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        };
    }

    /// <summary>
    /// The household's pay into the bills account, each keeping some, then on to the savings accounts and rent. The
    /// lines are those of <see cref="PaydayAllocationAsync"/> without the pension and what's left.
    /// </summary>
    /// <param name="scenario">The scenario the user is in, already seeded by <see cref="SeedAsync"/>.</param>
    /// <param name="username">The user.</param>
    /// <param name="selfId">The user in their household.</param>
    /// <param name="partnerId">Their partner in it.</param>
    /// <returns>The allocation, to save as the user.</returns>
    public static async Task<SavePaydayAllocation> HouseholdPaydayAsync(TestingScenario scenario, string username,
        Guid selfId, Guid partnerId)
    {
        SavePaydayAllocation own = await PaydayAllocationAsync(scenario, username);
        PaydayAllocationLine rent = own.Lines.Single(static x => x.Name == "Rent");
        rent.Destination = AllocationDestination.OffFinTrack;

        return new SavePaydayAllocation
        {
            AccountId = scenario.AccountMappings[BillsAccount],
            Basis = AllocationBasis.HouseholdPay,
            Sharing = PotSharing.KeepSome,
            Payers =
            [
                new PaydayPayer { MemberId = selfId, AccountId = scenario.AccountMappings[Current], Kept = 550m },
                new PaydayPayer { MemberId = partnerId, Kept = 500m }
            ],
            Lines =
            [
                .. own.Lines.Where(static x => x.Kind != AllocationLineKind.Remainder &&
                                               x.Amount != AllocationAmount.Percent)
            ]
        };
    }

    /// <summary>
    /// A connection to <paramref name="name"/>, with a made up logo of its initial on a coloured tile.
    /// </summary>
    private static BankConnection Connection(Guid userId, string name, string initial, string colour, DateTime now)
    {
        string svg = $"""
                      <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 40">
                        <rect width="40" height="40" rx="8" fill="{colour}"/>
                        <text x="20" y="27" font-family="sans-serif" font-size="20" font-weight="bold" fill="#fff" text-anchor="middle">{initial}</text>
                      </svg>
                      """;

        return new BankConnection(userId, $"ob-{Guid.NewGuid():N}", name, $"code-{Guid.NewGuid():N}",
            ["info", "accounts", "balance", "transactions", "offline_access"], Encoding.UTF8.GetBytes(svg),
            now.AddDays(-10), now.AddDays(80));
    }

    private static AccountBalance Balance(decimal balance, DateTime now) => new(balance, balance, now);

    /// <summary>
    /// A "Coffee" tag, and a rule adding it to coffee, for the rule editor's screenshot to preview.
    /// </summary>
    private static async Task AddCoffeeRuleAsync(TestingScenario scenario, string username,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        CustomClassification coffee = new(scenario.UserMappings[username], "Coffee");

        await using (FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync())
        {
            context.CustomClassifications.Add(coffee);
            await context.SaveChangesAsync();
        }

        await scenario.Do(s => s.RuleScenario.WithRule(RuleName, username, userId => new Rule(userId, RuleName, 0,
            RuleMatchMode.All, [new RuleCondition(RuleField.Description, RuleOperator.Contains, "Coffee")],
            [RuleAction.AddTag(coffee)])));
    }

    /// <summary>
    /// A day's pay, rent, shopping, eating out and travel on the everyday account.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="random">Picks the amounts.</param>
    /// <param name="transactions">Where they're added.</param>
    private static void AddEverydayTransactions(DateOnly day, Random random, List<TransactionDetails> transactions)
    {
        // Paid on the 1st, so whatever day the screenshots are taken this month has its pay in it
        if (day.Day == 1)
        {
            transactions.Add(Details("Monthly pay", 2200m, day, "Income"));
        }

        if (day.Day == 3)
        {
            transactions.Add(Details("Home rent", -950m, day, "Bills"));
        }

        if (day.Day == 18)
        {
            transactions.Add(Details("Online shop", -Money(random, 20m, 80m), day, "Shopping"));
        }

        switch (day.DayOfWeek)
        {
            case DayOfWeek.Monday:
                transactions.Add(Details("Train tickets", -Money(random, 14m, 26m), day, "Transport"));
                transactions.Add(Details("Coffee house", -Money(random, 3.2m, 4.6m), day, "Eating out"));
                break;
            case DayOfWeek.Tuesday:
            case DayOfWeek.Thursday:
                transactions.Add(Details("Coffee house", -Money(random, 3.2m, 4.6m), day, "Eating out"));
                break;
            case DayOfWeek.Wednesday:
                transactions.Add(Details("Corner shop", -Money(random, 8m, 25m), day, "Groceries"));
                break;
            case DayOfWeek.Friday when day.DayOfYear % 14 < 7:
                transactions.Add(Details("Noodle bar", -Money(random, 24m, 58m), day, "Eating out"));
                break;
            case DayOfWeek.Saturday:
                transactions.Add(Details("Supermarket", -Money(random, 55m, 110m), day, "Groceries"));
                break;
        }
    }

    /// <summary>
    /// The bills, each with its monthly payments linked, so the bills page shows them paid.
    /// </summary>
    /// <returns>The payments.</returns>
    private static async Task<List<TransactionDetails>> AddBillsAsync(TestingScenario scenario, string username,
        DateOnly start, DateOnly today)
    {
        List<TransactionDetails> payments = [];

        foreach ((string name, decimal amount, int dueDay, string category) in Bills)
        {
            DateOnly firstDue = FirstOnDay(start, dueDay);

            await scenario.Do(s => s.BillScenario.WithBill(name, username, Current, (userId, accountId) =>
                new Bill(userId, accountId, name, name, BillFrequency.Monthly, amount, firstDue, BillSource.Manual)));

            for (DateOnly due = firstDue; due < today; due = due.AddMonths(1))
            {
                string payment = $"{name} {due:yyyy-MM}";
                TransactionDetails details = Details(name, -amount, due, category);
                payments.Add(details);

                await scenario.Do(s => s.TransactionScenario.WithTransaction(payment, Current, details))
                    .Do(s => s.TransactionScenario.WithBillPayment(payment, name));
            }
        }

        return payments;
    }

    /// <summary>
    /// A move from the everyday account to savings each month, matched as a transfer so it isn't spending.
    /// </summary>
    /// <returns>Both sides of each move.</returns>
    private static async Task<List<TransactionDetails>> AddMovesToSavingsAsync(TestingScenario scenario,
        DateOnly start, DateOnly today)
    {
        List<TransactionDetails> moves = [];

        for (DateOnly day = FirstOnDay(start, 2); day < today; day = day.AddMonths(1))
        {
            string outName = $"{ToSavings} {day:yyyy-MM}";
            string inName = $"{FromCurrent} {day:yyyy-MM}";

            // Labelled a transfer by the bank, as the matcher needs to be sure when sharing makes it run again
            TransactionDetails moveOut = Details(ToSavings, -ToSavingsEachMonth, day, "Transfer") with
            {
                LabelledAsTransfer = true
            };

            TransactionDetails moveIn = Details(FromCurrent, ToSavingsEachMonth, day, "Transfer") with
            {
                LabelledAsTransfer = true
            };

            moves.Add(moveOut);
            moves.Add(moveIn);

            await scenario.Do(s => s.TransactionScenario.WithTransaction(outName, Current, moveOut))
                .Do(s => s.TransactionScenario.WithTransaction(inName, Savings, moveIn))
                .Do(s => s.TransactionScenario.WithTransfer(outName))
                .Do(s => s.TransactionScenario.WithTransfer(inName));
        }

        return moves;
    }

    /// <summary>
    /// Each day's closing balances, worked back from today's through the transactions, and the net worth they add up
    /// to, as a sync and the backfill would leave them.
    /// </summary>
    private static async Task AddBalanceHistoryAsync(TestingScenario scenario, string username, DateOnly start,
        DateOnly today, DateTime now, Dictionary<string, List<TransactionDetails>> byAccount,
        IDbContextFactory<FinanceTrackerContext> dbContextFactory)
    {
        Guid userId = scenario.UserMappings[username];
        Dictionary<string, decimal> balances = new()
        {
            [Current] = CurrentBalance,
            [Savings] = SavingsBalance,
            [BillsAccount] = BillsAccountBalance,
            [HolidaySaver] = HolidaySaverBalance
        };

        await using FinanceTrackerContext context = await dbContextFactory.CreateDbContextAsync();

        for (DateOnly day = today; day >= start; day = day.AddDays(-1))
        {
            DateTime asOf = day == today ? now : day.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            List<BalanceSnapshot> snapshots = [];

            foreach ((string account, decimal balance) in balances)
            {
                snapshots.Add(new BalanceSnapshot(userId, scenario.AccountMappings[account], day,
                    new AccountBalance(balance, balance, asOf), BalanceSnapshotSource.Synced, isStale: false));
            }

            context.BalanceSnapshots.AddRange(snapshots);
            context.NetWorthSnapshots.Add(new NetWorthSnapshot(userId, day, snapshots));

            // The day before closed on this day's balance less what moved on this day
            foreach (string account in balances.Keys.ToList())
            {
                balances[account] -= byAccount[account]
                    .Where(x => DateOnly.FromDateTime(x.OccurredAt) == day)
                    .Sum(static x => x.Amount);
            }
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The first <paramref name="dayOfMonth"/> on or after <paramref name="from"/>.
    /// </summary>
    private static DateOnly FirstOnDay(DateOnly from, int dayOfMonth)
    {
        DateOnly candidate = new(from.Year, from.Month, dayOfMonth);

        if (candidate < from)
        {
            return candidate.AddMonths(1);
        }

        return candidate;
    }

    /// <summary>
    /// An amount between <paramref name="min"/> and <paramref name="max"/>, to the penny.
    /// </summary>
    private static decimal Money(Random random, decimal min, decimal max) =>
        Math.Round(min + (max - min) * (decimal)random.NextDouble(), 2);

    /// <summary>
    /// A settled transaction at midday on <paramref name="day"/>, tagged by the bank as <paramref name="category"/>.
    /// </summary>
    private static TransactionDetails Details(string description, decimal amount, DateOnly day, string category)
    {
        TransactionType type = amount < 0 ? TransactionType.Debit : TransactionType.Credit;
        string providerCategory = amount < 0 ? "PURCHASE" : "CREDIT";

        return new TransactionDetails($"tx-{Guid.NewGuid():N}", description, type, providerCategory, amount, "GBP",
            day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc), false, [category], TransactionMetadata.None,
            false);
    }
}
