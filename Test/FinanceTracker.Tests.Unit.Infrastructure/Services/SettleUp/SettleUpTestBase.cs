using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.SettleUp;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.SettleUp;

/// <summary>
/// Two users, each with an everyday account, the first with a household member Sam, for the settle up tests.
/// </summary>
public abstract class SettleUpTestBase : InfrastructureTestBase
{
    protected const string Username = "primary";
    protected const string OtherUsername = "other";
    protected const string Everyday = "everyday";
    protected const string OthersEveryday = "others-everyday";
    protected const string Sam = "sam";

    /// <summary>
    /// Midday yesterday, so payments fall on one day wherever the clock is.
    /// </summary>
    protected static readonly DateTime Paid = DateTime.UtcNow.Date.AddDays(-1).AddHours(12);

    /// <summary>
    /// The day of <see cref="Paid"/>.
    /// </summary>
    protected static readonly DateOnly PaidOn = DateOnly.FromDateTime(Paid);

    [Before(Test)]
    public async Task SetUpUsersAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser("Pat", "Primary", "pat@example.com", Username))
            .Do(s => s.UserScenario.WithUser("Sam", "Other", "sam@example.com", OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("others-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount(Everyday, "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-1", "TRANSACTION", "Everyday", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount(OthersEveryday, "others-bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-2", "TRANSACTION", "Everyday", "GBP")))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember(Sam, Username, static userId =>
                new HouseholdMember(userId, "Sam", "Other", null)));

    /// <summary>
    /// The settle up service as <paramref name="username"/>.
    /// </summary>
    /// <param name="username">Who it's for, the first user unless said.</param>
    protected SettleUpService Subject(string username = Username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<SettleUpService>.Instance,
            new FixedTimeProvider(DateTime.UtcNow, TimeZoneInfo.Utc));

    /// <summary>
    /// A booked transaction on an account.
    /// </summary>
    /// <param name="name">Its name in the scenario.</param>
    /// <param name="description">What the bank calls it.</param>
    /// <param name="amount">Negative for money out.</param>
    /// <param name="account">Which account, the first user's unless said.</param>
    protected Task<TestingScenario> WithTransactionAsync(string name, string description, decimal amount,
        string account = Everyday)
    {
        TransactionDetails details = new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Type = amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            Category = "PURCHASE",
            ProviderClassifications = [],
            Amount = amount,
            OccurredAt = Paid,
            IsPending = false,
            LabelledAsTransfer = false
        };

        return Scenario.Do(s => s.TransactionScenario.WithTransaction(name, account, details));
    }

    /// <summary>
    /// Splits a transaction in half, the second half for <paramref name="memberId"/>.
    /// </summary>
    /// <param name="name">The transaction, by its scenario name.</param>
    /// <param name="memberId">Who owes the second half.</param>
    protected async Task HalveWithAsync(string name, Guid memberId)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid id = Scenario.TransactionMappings[name];
        BankTransaction transaction = await context.BankTransactions.SingleAsync(x => x.Id == id, CancellationToken);
        decimal half = transaction.Amount / 2;

        transaction.Split([new TransactionSplit(half, null, null), new TransactionSplit(half, null, null, memberId)],
            [], transaction.UserId);

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// Says a transaction moved money with <paramref name="memberId"/>.
    /// </summary>
    /// <param name="name">The transaction, by its scenario name.</param>
    /// <param name="memberId">Who with.</param>
    protected async Task WithMemberAsync(string name, Guid memberId)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid id = Scenario.TransactionMappings[name];
        BankTransaction transaction = await context.BankTransactions.SingleAsync(x => x.Id == id, CancellationToken);
        transaction.DecideTransfer(TransferInfo.WithHouseholdMember(memberId, DateTime.UtcNow));
        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// Links the two users, each with the other as a household member. The second user's member for the first is
    /// returned.
    /// </summary>
    protected async Task<Guid> LinkAsync()
    {
        Guid first = Scenario.UserMappings[Username];
        Guid second = Scenario.UserMappings[OtherUsername];

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        UserLink link = new(first, second, DateTime.UtcNow);
        link.Accept(second, DateTime.UtcNow);
        context.UserLinks.Add(link);

        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        HouseholdMember sam = await context.HouseholdMembers.SingleAsync(x => x.Id == samId, CancellationToken);
        sam.LinkToUser(second, "Sam", "Other");

        HouseholdMember pat = new(second, "Pat", "Primary", null);
        pat.LinkToUser(first, "Pat", "Primary");
        context.HouseholdMembers.Add(pat);

        await context.SaveChangesAsync(CancellationToken);

        return pat.Id;
    }
}
