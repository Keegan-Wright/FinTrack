using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// The read endpoints over a user's synced data accounts, transactions, reports, dashboard and calendar. Each test
/// seeds one account with a debit and a credit in March 2026.
/// </summary>
public class TransactionDataApiTests : IntegrationTestBase
{
    [Test]
    public async Task HideThenShowBankClassification_ChangesTheTagsAndWhatsHidden()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("mortgage", "main",
                new TransactionDetailsFaker().Generate() with { ProviderClassifications = ["Bills", "TV"] }));

        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();
        Guid id = Scenario.TransactionMappings["mortgage"];

        // Act
        Transaction hidden = await service.HideBankClassificationAsync(id,
            new ChangeBankClassification { Classification = "TV" }, CancellationToken);

        Transaction shown = await service.ShowBankClassificationAsync(id,
            new ChangeBankClassification { Classification = "TV" }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(hidden.Tags).IsEquivalentTo(["Bills"]);
            await Assert.That(hidden.HiddenBankClassifications.Single().Classification).IsEqualTo("TV");
            await Assert.That(shown.Tags).IsEquivalentTo(["Bills", "TV"]);
        }
    }

    [Test]
    public async Task HideBankClassification_TheBankDidntSend_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("mortgage", "main",
                new TransactionDetailsFaker().Generate() with { ProviderClassifications = ["Bills"] }));

        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.HideBankClassificationAsync(
            Scenario.TransactionMappings["mortgage"], new ChangeBankClassification { Classification = "TV" },
            CancellationToken));
    }

    private static readonly DateTime Coffee = new(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Salary = new(2026, 3, 25, 9, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task Accounts_AreListedWithTheirRecentTransactions()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();

        // Act
        List<AccountAndTransactions> accounts = await ApiFor(user).Get<IAccountService>()
            .GetAccountsAndMostRecentTransactionsAsync(5, CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts).Count().IsEqualTo(1);
            await Assert.That(accounts[0].Transactions!.Select(x => x.Amount)).IsEquivalentTo([-3.50m, 2000m]);
        }
    }

    [Test]
    public async Task Transactions_AreFilteredByTheSharedFilterBody()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();
        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        List<Transaction> debits = await service
            .GetAllTransactionsAsync(new FilterTransactions { Types = ["debit"] }, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(debits).Count().IsEqualTo(1);
            await Assert.That(debits[0].Amount).IsEqualTo(-3.50m);
            await Assert.That(debits[0].TransactionTime).IsEqualTo(Coffee);
            await Assert.That(debits[0].Tags).Contains("Groceries");
        }
    }

    [Test]
    public async Task TransactionPage_IsFilteredAndCounted()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();
        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        TransactionPage page = await service.GetTransactionPageAsync(new TransactionPageRequest
        {
            Filter = new FilterTransactions { Types = ["debit"] },
            Sorts = [new TransactionSort { Column = TransactionSortColumn.Amount }]
        }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(page.TotalCount).IsEqualTo(1);
            await Assert.That(page.Transactions.Single().Amount).IsEqualTo(-3.50m);
            await Assert.That(page.Transactions.Single().Tags).Contains("Groceries");
        }
    }

    [Test]
    public async Task TransactionPage_TooBig_IsRefused()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();
        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        HttpRequestException? refused = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.GetTransactionPageAsync(
                new TransactionPageRequest { PageSize = TransactionPageRequest.MaxPageSize + 1 }, CancellationToken));

        // Assert
        await Assert.That(refused!.StatusCode).IsEqualTo(System.Net.HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task TransactionFilters_ListTheUsersValues()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();
        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        List<TransactionAccountFilter> accounts = await service.GetAccountsForTransactionFiltersAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        List<TransactionProviderFilter> providers =
            await service.GetProvidersForTransactionFiltersAsync(CancellationToken).ToListAsync(CancellationToken);

        List<TransactionTypeFilter> types = await service.GetTypesForTransactionFiltersAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        List<TransactionCategoryFilter> categories = await service
            .GetCategoriesForTransactionFiltersAsync(CancellationToken).ToListAsync(CancellationToken);

        List<TransactionTagFilter> tags = await service.GetTagsForTransactionFiltersAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts.Select(x => x.AccountId)).IsEquivalentTo([Scenario.AccountMappings["main"]]);

            await Assert.That(providers.Select(x => x.ProviderId))
                .IsEquivalentTo([Scenario.ConnectionMappings["bank"]]);

            await Assert.That(types.Select(x => x.TransactionType)).IsEquivalentTo(["Debit", "Credit"]);
            await Assert.That(categories.Select(x => x.TransactionCategory)).IsEquivalentTo(["PURCHASE", "CREDIT"]);
            await Assert.That(tags.Select(x => x.Tag)).Contains("Groceries");
        }
    }

    [Test]
    public async Task Reports_ComeBackWithTheirBreakdowns()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();
        IReportService service = ApiFor(user).Get<IReportService>();
        FilterTransactions request = new();

        // Act
        List<SpentInTimePeriodReport> inPeriod = await service
            .GetSpentInTimePeriodReportAsync(request, CancellationToken).ToListAsync(CancellationToken);

        List<SpentInCategoryReport> byCategory = await service
            .GetCategoryBreakdownReportAsync(request, CancellationToken).ToListAsync(CancellationToken);

        List<SpentInAccountReport> byAccount = await service.GetAccountBreakdownReportAsync(request, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        SpentInTimePeriodReport report = inPeriod.Single();

        using (Assert.Multiple())
        {
            await Assert.That(report.TotalIn).IsEqualTo(2000m);
            await Assert.That(report.TotalOut).IsEqualTo(-3.50m);
            // The breakdowns only arrive if the getter only collections deserialise
            await Assert.That(report.YearlyBreakdown.Single().Year).IsEqualTo(2026);

            await Assert.That(report.YearlyBreakdown.Single().MonthlyBreakdown
                    .Single(static x => x.TotalTransactions > 0).DailyBreakdown.Select(x => x.Day))
                .IsEquivalentTo([10, 25]);

            await Assert.That(byCategory.Select(x => x.Category)).Contains("Groceries");
            await Assert.That(byAccount.Single().TotalTransactions).IsEqualTo(2);
        }
    }

    [Test]
    public async Task Dashboard_TotalsThePeriodAndListsUpcomingPayments()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();
        IDashboardService service = ApiFor(user).Get<IDashboardService>();

        // Act
        SpentInTimePeriod spent = await service.GetSpentInTimePeriod(
            new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 31, 0, 0, 0, DateTimeKind.Utc), CancellationToken);

        List<UpcomingPayment> upcoming =
            await service.GetUpcomingPaymentsAsync(5, CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(spent.TotalIn).IsEqualTo(2000m);
            await Assert.That(spent.TotalOut).IsEqualTo(-3.50m);
            await Assert.That(upcoming.Select(x => x.PaymentName)).IsEquivalentTo(["Rent"]);
        }
    }

    [Test]
    public async Task SplitThenUnsplit_ChangesThePartsAndKeepsTheTags()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync(isPending: false);
        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();
        Guid id = Scenario.TransactionMappings["shop"];
        Guid groceries = Scenario.ClassificationMappings["groceries"];

        // Act
        Transaction split = await service.SplitAsync(id, new SplitTransaction
        {
            Parts =
            [
                new SplitTransactionPart { Amount = -60m, TagId = groceries, Note = "Food" },
                new SplitTransactionPart { Amount = -40m }
            ]
        }, CancellationToken);

        Transaction whole = await service.UnsplitAsync(id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(split.Splits.Select(static x => x.Tag)).IsEquivalentTo(["Groceries", null]);
            await Assert.That(split.CustomTags).IsEquivalentTo(["Groceries"]);
            await Assert.That(whole.Splits).IsEmpty();
            await Assert.That(whole.CustomTags).IsEquivalentTo(["Groceries"]);
        }
    }

    [Test]
    public async Task ChangeNote_IsKept_AndTheSearchFindsIt()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("coffee", "main",
                new TransactionDetailsFaker().Generate() with { Description = "CAFE 12" }));

        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        Transaction noted = await service.ChangeNoteAsync(Scenario.TransactionMappings["coffee"],
            new ChangeTransactionNote { Note = "Coffee with Jo" }, CancellationToken);

        List<Transaction> found = await service
            .GetAllTransactionsAsync(new FilterTransactions { SearchTerm = "coffee with" }, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(noted.Note).IsEqualTo("Coffee with Jo");
            await Assert.That(found.Select(static x => x.Description)).IsEquivalentTo(["CAFE 12"]);
        }
    }

    [Test]
    public async Task ChangeNote_TooLong_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("coffee", "main", new TransactionDetailsFaker().Generate()));

        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.ChangeNoteAsync(Scenario.TransactionMappings["coffee"],
                new ChangeTransactionNote { Note = new string('a', ChangeTransactionNote.MaxNoteLength + 1) },
                CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Split_Pending_ThrowsWithTheReason()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync(isPending: true);
        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        CannotSplitTransactionException? exception = await Assert.ThrowsAsync<CannotSplitTransactionException>(() =>
            service.SplitAsync(Scenario.TransactionMappings["shop"], new SplitTransaction
            {
                Parts = [new SplitTransactionPart { Amount = -60m }, new SplitTransactionPart { Amount = -40m }]
            }, CancellationToken));

        // Assert
        await Assert.That(exception!.Message).Contains("pending");
    }

    [Test]
    public async Task Split_OnePart_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync(isPending: false);

        using HttpRequestMessage request = new(HttpMethod.Put,
            $"{ApiRoutes.Transactions}/{Scenario.TransactionMappings["shop"]}/splits");

        request.Headers.Add(ApiHeaders.Request, "1");

        request.Content = JsonContent.Create(new SplitTransaction
        {
            Parts = [new SplitTransactionPart { Amount = -100m }]
        });

        // Act
        HttpResponseMessage response = await user.Client.SendAsync(request, HttpCompletionOption.ResponseContentRead,
            CancellationToken);

        string body = await response.Content.ReadAsStringAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            await Assert.That(body).Contains("at least two parts");
        }
    }

    [Test]
    public async Task ChangePurchaseDates_OnMoneyOut_AreKept()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync(isPending: false);
        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();
        Guid id = Scenario.TransactionMappings["shop"];

        Transaction shop = await service.GetAllTransactionsAsync(new FilterTransactions(), CancellationToken)
            .SingleAsync(x => x.TransactionId == id, CancellationToken);

        DateOnly boughtOn = DateOnly.FromDateTime(shop.TransactionTime);

        // Act
        Transaction changed = await service.ChangePurchaseDatesAsync(id,
            new ChangePurchaseDates { ReturnBy = boughtOn.AddDays(30), WarrantyUntil = boughtOn.AddYears(1) },
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.ReturnBy).IsEqualTo(boughtOn.AddDays(30));
            await Assert.That(changed.WarrantyUntil).IsEqualTo(boughtOn.AddYears(1));
        }
    }

    [Test]
    public async Task ChangePurchaseDates_OnMoneyIn_SaysWhyNot()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "main",
                new TransactionDetailsFaker().Generate() with { Amount = 2_000m, Type = TransactionType.Credit }));

        ITransactionsService service = ApiFor(user).Get<ITransactionsService>();

        // Act
        RuleBrokenException? exception = await Assert.ThrowsAsync<RuleBrokenException>(() =>
            service.ChangePurchaseDatesAsync(Scenario.TransactionMappings["pay"],
                new ChangePurchaseDates { ReturnBy = new DateOnly(2030, 1, 1) }, CancellationToken));

        // Assert
        await Assert.That(exception!.Message).IsEqualTo("Only money out has a return or warranty date.");
    }

    private async Task<SignedInUser> SeedShopAsync(bool isPending)
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.ClassificationScenario.WithClassification("groceries", user.Username, "Groceries"))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                new TransactionDetailsFaker().Generate() with { Amount = -100m, IsPending = isPending }));

        return user;
    }

    [Test]
    public async Task Calendar_PlacesTransactionsOnTheirDays()
    {
        // Arrange
        SignedInUser user = await SeedUserAsync();

        // Act
        List<CalendarItems> days = await ApiFor(user).Get<ICalendarService>()
            .GetMonthItemsAsync(3, 2026, CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(days).Count().IsEqualTo(31);

            await Assert.That(days.Single(x => x.Date.Day == 10).Transactions.Select(x => x.Amount))
                .IsEquivalentTo([-3.50m]);

            await Assert.That(days.Single(x => x.Date.Day == 25).Transactions.Select(x => x.Amount))
                .IsEquivalentTo([2000m]);
        }
    }

    private async Task<SignedInUser> SeedUserAsync()
    {
        SignedInUser user = await RegisterUserAsync();

        DateOnly rentDue = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithBalance("main"))
            .Do(s => s.BillScenario.WithBill("rent", user.Username, "main", (userId, accountId) =>
                new Bill(userId, accountId, "Rent", "Landlord", BillFrequency.Quarterly, 650m, rentDue,
                    BillSource.Manual)))
            .Do(s => s.TransactionScenario.WithTransaction("coffee", "main", Details(-3.50m, TransactionType.Debit,
                "PURCHASE", Coffee, ["Groceries"])))
            .Do(s => s.TransactionScenario.WithTransaction("salary", "main", Details(2000m, TransactionType.Credit,
                "CREDIT", Salary, [])));

        return user;
    }

    private static TransactionDetails Details(decimal amount, TransactionType type, string category,
        DateTime occurredAt, string[] classifications) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            Type = type,
            Category = category,
            OccurredAt = occurredAt,
            ProviderClassifications = classifications
        };
}
