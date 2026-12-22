using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.SavingsGoals;

/// <summary>
/// Works out what a <see cref="SavingsGoal"/> has saved from its source, and whether it's on track for its target.
/// </summary>
public static class SavingsGoalCalculator
{
    /// <summary>
    /// How <paramref name="goal"/> is doing today.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="accountBalance">The current balance of the goal's account, null when it has none or the account
    /// has gone.</param>
    /// <param name="transactions">The user's transactions, at least those from the goal's
    /// <see cref="SavingsGoal.TrackedFrom"/> on.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls on the day it was where they are.</param>
    /// <param name="today">Today where the user is.</param>
    public static SavingsGoalProgress Progress(SavingsGoal goal, decimal? accountBalance,
        IEnumerable<BankTransaction> transactions, TimeZoneInfo timeZone, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(goal);
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(timeZone);

        decimal saved = Saved(goal, accountBalance, transactions, timeZone);

        return new SavingsGoalProgress(saved, ReachedBy(goal, saved, today), NeededPerMonth(goal, saved, today),
            OnTrack(goal, saved, today));
    }

    /// <summary>
    /// What's saved now, from wherever the goal's source says.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="accountBalance">The current balance of the goal's account, null when it has none.</param>
    /// <param name="transactions">The user's transactions.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls on the day it was where they are.</param>
    private static decimal Saved(SavingsGoal goal, decimal? accountBalance,
        IEnumerable<BankTransaction> transactions, TimeZoneInfo timeZone)
    {
        switch (goal.Source)
        {
            case SavingsGoalSource.Account:
                return accountBalance ?? 0;
            case SavingsGoalSource.Tags:
                return goal.Saved + Tagged(goal, transactions, timeZone);
            default:
                return goal.Saved;
        }
    }

    /// <summary>
    /// What a goal tracking tags had saved at the end of each day from the day it tracks from to
    /// <paramref name="today"/>: its starting amount plus what's counted, see <see cref="Progress"/>. Empty for any
    /// other goal, an account goal's history being its account's balances.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="transactions">The user's transactions, at least those from the goal's
    /// <see cref="SavingsGoal.TrackedFrom"/> on.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls on the day it was where they are.</param>
    /// <param name="today">Today where the user is.</param>
    public static IReadOnlyList<SavedOn> History(SavingsGoal goal, IEnumerable<BankTransaction> transactions,
        TimeZoneInfo timeZone, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(goal);
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(timeZone);

        if (goal.Source != SavingsGoalSource.Tags || goal.TrackedFrom is not { } from)
        {
            return [];
        }

        Dictionary<DateOnly, decimal> savedOn = Counted(goal, transactions, timeZone)
            .GroupBy(x => x.OccurredAt.LocalDayIn(timeZone))
            .ToDictionary(static x => x.Key, x => x.Sum(t => SavedBy(goal, t)));

        List<SavedOn> history = [];
        decimal saved = goal.Saved;

        for (DateOnly day = from; day <= today; day = day.AddDays(1))
        {
            saved += savedOn.GetValueOrDefault(day);
            history.Add(new SavedOn(day, saved));
        }

        return history;
    }

    /// <summary>
    /// What the tagged transactions saved, of a split transaction only the parts with the goal's tags. Saving into an
    /// account here, money in less money out. Saving somewhere FinTrack can't see, money out less money back in.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="transactions">The user's transactions.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls on the day it was where they are.</param>
    private static decimal Tagged(SavingsGoal goal, IEnumerable<BankTransaction> transactions, TimeZoneInfo timeZone) =>
        Counted(goal, transactions, timeZone).Sum(x => SavedBy(goal, x));

    /// <summary>
    /// How much <paramref name="transaction"/> adds to the goal, less than nothing when it takes from it.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="transaction">A transaction that counts towards it.</param>
    private static decimal SavedBy(SavingsGoal goal, BankTransaction transaction)
    {
        decimal amount = transaction.AmountUnder(goal.TagIds);

        if (goal.Direction == SavingsDirection.MoneyOut)
        {
            return -amount;
        }

        return amount;
    }

    /// <summary>
    /// The transactions that count towards the goal. When both halves of a transfer are tagged, only the half going the
    /// way the goal saves counts, money in or money out, so a rule tagging both sides doesn't cancel itself out.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="transactions">The user's transactions.</param>
    /// <param name="timeZone">Where the user is, so a transaction falls on the day it was where they are.</param>
    private static List<BankTransaction> Counted(SavingsGoal goal, IEnumerable<BankTransaction> transactions,
        TimeZoneInfo timeZone)
    {
        List<BankTransaction> tagged = transactions.Where(x => goal.Counts(x, timeZone)).ToList();
        HashSet<Guid> taggedIds = tagged.Select(static x => x.Id).ToHashSet();

        return tagged.Where(x => !IsOtherHalfOfTaggedTransfer(goal, x, taggedIds)).ToList();
    }

    /// <summary>
    /// The half of a transfer whose other half is tagged too that goes against the goal's direction.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="transaction">The transaction to check.</param>
    /// <param name="taggedIds">The transactions with one of the goal's tags.</param>
    private static bool IsOtherHalfOfTaggedTransfer(SavingsGoal goal, BankTransaction transaction,
        HashSet<Guid> taggedIds)
    {
        if (transaction.Transfer?.PartnerTransactionId is not { } partnerId || !taggedIds.Contains(partnerId))
        {
            return false;
        }

        if (goal.Direction == SavingsDirection.MoneyOut)
        {
            return transaction.Amount > 0;
        }

        return transaction.Amount < 0;
    }

    /// <summary>
    /// Saving the monthly contribution from next month on.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="saved">What's saved now.</param>
    /// <param name="today">Today where the user is.</param>
    private static DateOnly? ReachedBy(SavingsGoal goal, decimal saved, DateOnly today) =>
        ReachedBy(goal.Target, saved, goal.MonthlyContribution, today);

    /// <summary>
    /// When saving <paramref name="monthlyContribution"/> from next month on reaches <paramref name="target"/>, the
    /// first of that month. Null without a target or contribution, or once it's reached.
    /// </summary>
    /// <param name="target">The goal's target.</param>
    /// <param name="saved">What's saved now.</param>
    /// <param name="monthlyContribution">What's saved each month.</param>
    /// <param name="today">Today where the user is.</param>
    public static DateOnly? ReachedBy(decimal target, decimal saved, decimal monthlyContribution, DateOnly today)
    {
        decimal toGo = target - saved;

        if (target <= 0 || monthlyContribution <= 0 || toGo <= 0)
        {
            return null;
        }

        int months = (int)Math.Ceiling(toGo / monthlyContribution);
        DateOnly firstOfMonth = new(today.Year, today.Month, 1);

        return firstOfMonth.AddMonths(months);
    }

    /// <summary>
    /// The months from next month to the target date's month, each taking an even share of what's left.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="saved">What's saved now.</param>
    /// <param name="today">Today where the user is.</param>
    private static decimal? NeededPerMonth(SavingsGoal goal, decimal saved, DateOnly today)
    {
        if (goal.Target <= 0 || goal.TargetDate is not { } targetDate)
        {
            return null;
        }

        int months = MonthsUntil(today, DateOnly.FromDateTime(targetDate));

        if (months <= 0)
        {
            return null;
        }

        decimal toGo = Math.Max(0, goal.Target - saved);

        return Math.Ceiling(toGo / months * 100) / 100;
    }

    /// <summary>
    /// Whether saving the monthly contribution reaches the target by the target date. Null without a target, a date or
    /// a contribution.
    /// </summary>
    /// <param name="goal">The goal to work out.</param>
    /// <param name="saved">What's saved now.</param>
    /// <param name="today">Today where the user is.</param>
    private static bool? OnTrack(SavingsGoal goal, decimal saved, DateOnly today)
    {
        if (goal.Target <= 0)
        {
            return null;
        }

        if (saved >= goal.Target)
        {
            return true;
        }

        if (goal.TargetDate is not { } targetDate || goal.MonthlyContribution <= 0)
        {
            return null;
        }

        int months = MonthsUntil(today, DateOnly.FromDateTime(targetDate));

        return saved + goal.MonthlyContribution * Math.Max(months, 0) >= goal.Target;
    }

    /// <summary>
    /// How many months from this month to the target date's month.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    /// <param name="targetDate">The target date.</param>
    private static int MonthsUntil(DateOnly today, DateOnly targetDate) =>
        (targetDate.Year - today.Year) * 12 + targetDate.Month - today.Month;
}
