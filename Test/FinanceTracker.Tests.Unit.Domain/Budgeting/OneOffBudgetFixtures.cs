using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Tests.Unit.Domain.Budgeting;

/// <summary>
/// A trip from 1 to 14 June 2026 with £1,500 to spend, and the transactions the one-off budget tests count.
/// </summary>
internal static class OneOffBudgetFixtures
{
    public static readonly Guid UserId = Guid.NewGuid();
    public static readonly BankAccount Account = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");
    public static readonly CustomClassification Holiday = new(UserId, "Holiday");
    public static readonly CustomClassification EatingOut = new(UserId, "Eating out");
    public static readonly DateOnly StartsOn = new(2026, 6, 1);
    public static readonly DateOnly EndsOn = new(2026, 6, 14);

    /// <summary>
    /// The trip's details, counting from its first day unless given.
    /// </summary>
    public static OneOffBudgetDetails TripDetails(DateOnly? countsFrom = null, decimal total = 1500m,
        bool keepsOutOfMonthly = false) =>
        new(StartsOn, EndsOn, countsFrom ?? StartsOn, total, keepsOutOfMonthly);

    /// <summary>
    /// The trip as a one-off budget on its tags.
    /// </summary>
    public static Budget Trip(DateOnly? countsFrom = null, decimal total = 1500m, bool keepsOutOfMonthly = false,
        params Guid[] tagIds) =>
        new(UserId, "Spain", tagIds.Length == 0 ? [Holiday.Id] : tagIds, [],
            TripDetails(countsFrom, total, keepsOutOfMonthly));

    /// <summary>
    /// A card purchase carrying the tags, or a refund of one when <paramref name="amount"/> is money in.
    /// </summary>
    public static BankTransaction Tagged(decimal amount, DateOnly on, params Guid[] tagIds) =>
        Import(amount, on, false, tagIds);

    public static BankTransaction Pending(decimal amount, DateOnly on, params Guid[] tagIds) =>
        Import(amount, on, true, tagIds);

    /// <summary>
    /// One payment split into parts, each with its own tag or none.
    /// </summary>
    public static BankTransaction Split(DateOnly on, params (decimal Amount, CustomClassification? Tag)[] parts)
    {
        BankTransaction transaction = Import(parts.Sum(static x => x.Amount), on, false, []);

        transaction.Split(parts.Select(static x => new TransactionSplit(x.Amount, x.Tag?.Id, null)).ToList(),
            parts.Select(static x => x.Tag).OfType<CustomClassification>().ToList(), transaction.UserId);

        return transaction;
    }

    private static BankTransaction Import(decimal amount, DateOnly on, bool pending, Guid[] tagIds)
    {
        BankTransaction transaction = BankTransaction.Import(Account, new TransactionDetails(
            Guid.NewGuid().ToString(), "PURCHASE", amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            "PURCHASE", amount, "GBP", on.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc), pending, [],
            TransactionMetadata.None, false));

        // Tagged as a rule would, which takes the tag ids as they are
        Guid ruleId = Guid.NewGuid();

        transaction.ApplyRules(new RuleOutcome(tagIds.Select(x => new RuleTag(x, ruleId)).ToList(), null),
            DateTime.UtcNow);

        return transaction;
    }
}
