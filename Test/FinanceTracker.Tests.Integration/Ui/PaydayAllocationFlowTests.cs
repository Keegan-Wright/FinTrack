using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Setting up a payday allocation from the page, and its lines ticking off, by a transfer FinTrack sees or by hand.
/// Both have to fit and work on a phone as well as a desktop.
/// </summary>
[ParallelLimiter<UiParallelLimit>]
public class PaydayAllocationFlowTests : UiTestBase
{
    private const string Everyday = "Everyday";
    private const string Saver = "Saver";

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task SetUp_FromTheSuggestionWithALineAdded_ListsItToMove(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await SeedAccountsAsync(user);
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/PaydayAllocation");

        // Act, where the money comes from, which sets up the suggestion
        await Button(page, "Where it comes from").ClickAsync();
        ILocator dialog = Dialog(page);
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await ChooseOptionAsync(page, dialog, "The account it arrives in", Everyday);
        await ChooseOptionAsync(page, dialog, "What's shared out", "A set amount I move in");
        await dialog.GetByLabel("Amount moved in each payday").FillAsync("1000");
        List<string> sourceProblems = await AccessibilityProblemsAsync(page);
        List<string> sourceTooWide = await WhatScrollsSidewaysAsync(page);
        await Button(page, "OK").ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByText("£1,000.00 to share out").First).ToBeVisibleAsync();

        // Act, a line moving money to the saver
        await Button(page, "Add line").ClickAsync();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await ChooseOptionAsync(page, dialog, "What it's for", "Somewhere else");
        await dialog.GetByLabel("Name").FillAsync("Saver top-up");
        await ChooseOptionAsync(page, dialog, "Where the money goes", "Another of your accounts");
        await ChooseOptionAsync(page, dialog, "Account", Saver);
        await ChooseOptionAsync(page, dialog, "How much", "A set amount");
        await dialog.GetByLabel("Amount", new LocatorGetByLabelOptions { Exact = true }).FillAsync("200");
        List<string> lineProblems = await AccessibilityProblemsAsync(page);
        List<string> lineTooWide = await WhatScrollsSidewaysAsync(page);
        await Button(page, "OK").ClickAsync();

        // Assert
        await Assertions.Expect(dialog).ToBeHiddenAsync();

        await Assertions.Expect(page.GetByText("Saver top-up", new PageGetByTextOptions { Exact = true }))
            .ToBeVisibleAsync();

        await Assertions.Expect(page.GetByText("1 line to move")).ToBeVisibleAsync();

        using (Assert.Multiple())
        {
            await Assert.That(sourceProblems).IsEmpty();
            await Assert.That(sourceTooWide).IsEmpty();
            await Assert.That(lineProblems).IsEmpty();
            await Assert.That(lineTooWide).IsEmpty();
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Lines_SeenMovingThenTickedByHand_AreAllMoved(ScreenSize screen)
    {
        // Arrange, £200 to the saver already moved, rent still to pay off FinTrack
        SignedInUser user = await RegisterUserAsync();
        await SeedAccountsAsync(user);
        await SetUpAsync(user);
        await MovedToSaverAsync(user, 200m);
        IPage page = await OpenAsync(screen, user);

        // Act
        await GoToAsync(page, "/PaydayAllocation");

        await Assertions.Expect(page.GetByText("Seen moving", new PageGetByTextOptions { Exact = false }))
            .ToBeVisibleAsync();

        await Assertions.Expect(page.GetByText("1 line to move")).ToBeVisibleAsync();
        await page.GetByLabel("Rent, money moved").CheckAsync();

        // Assert
        await Assertions.Expect(page.GetByText("All moved")).ToBeVisibleAsync();

        await Assertions.Expect(page.GetByText("Ticked off", new PageGetByTextOptions { Exact = false }))
            .ToBeVisibleAsync();

        using (Assert.Multiple())
        {
            await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task HouseholdPay_SetUpThenTickedOff_SaysWhereItNeedsToGo(ScreenSize screen)
    {
        // Arrange, £1,000 shared out already, £200 of it to the saver and £650 rent
        SignedInUser user = await RegisterUserAsync(firstName: "Alex", lastName: "Example");
        await SeedAccountsAsync(user);
        IHouseholdMemberService household = ApiFor(user).Get<IHouseholdMemberService>();

        await household.UpdateOwnIncomeAsync(new UpdateOwnIncome { FollowsPay = false, MonthlyIncome = 3000m },
            CancellationToken);

        await household.AddHouseholdMemberAsync(
            new AddHouseholdMember { FirstName = "Sam", LastName = "Example", MonthlyIncome = 2000m },
            CancellationToken);

        await SetUpAsync(user);
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/PaydayAllocation");

        // Act, both are paid into accounts FinTrack doesn't see
        await Button(page, "Where it comes from").ClickAsync();
        ILocator dialog = Dialog(page);
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await ChooseOptionAsync(page, dialog, "What's shared out", "My household's pay");
        await dialog.GetByLabel("Alex Example keeps").FillAsync("550");
        List<string> sourceProblems = await AccessibilityProblemsAsync(page);
        List<string> sourceTooWide = await WhatScrollsSidewaysAsync(page);
        await Button(page, "OK").ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();

        await Assertions.Expect(page.GetByText("4 transfers to make")).ToBeVisibleAsync();
        await page.GetByLabel("Alex Example pays in, money moved").CheckAsync();
        await Assertions.Expect(page.GetByText("3 transfers to make")).ToBeVisibleAsync();
        await page.GetByLabel("Saver, money moved").CheckAsync();

        // Assert
        await Assertions.Expect(page.GetByText("2 transfers to make")).ToBeVisibleAsync();

        await Assertions.Expect(page.GetByText($"Stays in {Everyday}", new PageGetByTextOptions { Exact = true }))
            .ToBeVisibleAsync();

        using (Assert.Multiple())
        {
            await Assert.That(sourceProblems).IsEmpty();
            await Assert.That(sourceTooWide).IsEmpty();
            await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    /// <summary>
    /// An everyday account the money arrives in, and a saver.
    /// </summary>
    private Task<TestingScenario> SeedAccountsAsync(SignedInUser user) =>
        Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount(Everyday, "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "ext-everyday", "TRANSACTION", Everyday, "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount(Saver, "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "ext-saver", "SAVINGS", Saver, "GBP")));

    /// <summary>
    /// £1,000 moved into the everyday account, £200 of it to the saver, £650 rent paid off FinTrack, and what's left.
    /// </summary>
    private async Task SetUpAsync(SignedInUser user) =>
        await ApiFor(user).Get<IPaydayAllocationService>().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings[Everyday],
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 1000m,
            Lines =
            [
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Saver top-up",
                    Destination = AllocationDestination.Account,
                    DestinationAccountId = Scenario.AccountMappings[Saver], Amount = AllocationAmount.Fixed,
                    Value = 200m
                },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Elsewhere, Name = "Rent",
                    Destination = AllocationDestination.OffFinTrack, Amount = AllocationAmount.Fixed, Value = 650m
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

    /// <summary>
    /// <paramref name="amount"/> moved out of the everyday account today, matched as a transfer to the saver.
    /// </summary>
    private async Task MovedToSaverAsync(SignedInUser user, decimal amount)
    {
        const string moved = "moved to saver";
        DateTime now = NowFor(user);

        await Scenario.Do(s => s.TransactionScenario.WithTransaction(moved, Everyday,
            new TransactionDetails("tx-moved", "To saver", TransactionType.Debit, "TRANSFER", -amount, "GBP", now,
                false, [], TransactionMetadata.None, false)));

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid transactionId = Scenario.TransactionMappings[moved];

        BankTransaction movedOut = await context.BankTransactions.SingleAsync(x => x.Id == transactionId,
            CancellationToken);

        movedOut.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, partnerTransactionId: null,
            Scenario.AccountMappings[Saver], now));

        await context.SaveChangesAsync(CancellationToken);
    }
}
