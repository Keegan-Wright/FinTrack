using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.MoneyOwed;

/// <summary>
/// A user with an everyday account and a saver, for the money owed tests.
/// </summary>
public abstract class MoneyOwedTestBase : InfrastructureTestBase
{
    protected const string Username = "primary";
    protected const string OtherUsername = "other";
    protected const string Everyday = "everyday";
    protected const string Saver = "saver";

    /// <summary>
    /// Midday yesterday, so payments fall on one day wherever the clock is.
    /// </summary>
    protected static readonly DateTime Paid = DateTime.UtcNow.Date.AddDays(-1).AddHours(12);

    [Before(Test)]
    public async Task SetUpUserAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount(Everyday, "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-1", "TRANSACTION", "Everyday", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount(Saver, "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-2", "SAVINGS", "Saver", "GBP")));

    /// <summary>
    /// A transaction on one of the user's accounts.
    /// </summary>
    /// <param name="name">Its name in the scenario.</param>
    /// <param name="description">What the bank calls it.</param>
    /// <param name="amount">Negative for money out.</param>
    /// <param name="occurredAt">When it happened.</param>
    /// <param name="account">Which account, the everyday one unless said.</param>
    protected Task<TestingScenario> WithTransactionAsync(string name, string description, decimal amount,
        DateTime occurredAt, string account = Everyday)
    {
        TransactionDetails details = new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Type = amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            Category = "PURCHASE",
            ProviderClassifications = [],
            Amount = amount,
            OccurredAt = occurredAt,
            IsPending = false,
            LabelledAsTransfer = false
        };

        return Scenario.Do(s => s.TransactionScenario.WithTransaction(name, account, details));
    }
}
