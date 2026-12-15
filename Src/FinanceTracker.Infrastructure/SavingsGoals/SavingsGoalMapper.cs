using FinanceTracker.Domain.SavingsGoals;
using DomainSavingsDirection = FinanceTracker.Domain.SavingsGoals.SavingsDirection;
using DomainSavingsGoal = FinanceTracker.Domain.SavingsGoals.SavingsGoal;
using DomainSavingsGoalSource = FinanceTracker.Domain.SavingsGoals.SavingsGoalSource;
using SavingsDirection = FinanceTracker.Contracts.SavingsGoals.SavingsDirection;
using SavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;
using SavingsGoalSource = FinanceTracker.Contracts.SavingsGoals.SavingsGoalSource;

namespace FinanceTracker.Infrastructure.SavingsGoals;

/// <summary>
/// Between the domain's savings goals and their contracts. The sources share names, so they map by name.
/// </summary>
internal static class SavingsGoalMapper
{
    /// <param name="goal">The goal.</param>
    /// <param name="progress">How it's doing.</param>
    /// <param name="accountName">The backing account's name, null when it has none or it's been removed.</param>
    /// <param name="sharedBy">Whoever shares it with the user, null when it's theirs.</param>
    /// <param name="canChange">Whether the user can edit it.</param>
    /// <param name="tagNames">The user's tag names, by id.</param>
    /// <param name="isInView">Whether it shows in the user's chosen view.</param>
    public static SavingsGoal ToContract(DomainSavingsGoal goal, SavingsGoalProgress progress, string? accountName,
        string? sharedBy = null, bool canChange = true, Dictionary<Guid, string>? tagNames = null,
        bool isInView = true) =>
        new()
        {
            Id = goal.Id,
            Name = goal.Name,
            Saved = progress.Saved,
            MonthlyContribution = goal.MonthlyContribution,
            Target = goal.Target,
            TargetDate = goal.TargetDate,
            Source = Enum.Parse<SavingsGoalSource>(goal.Source.ToString()),
            StartingAmount = goal.Saved,
            AccountId = goal.AccountId,
            AccountName = accountName,
            TagIds = goal.TagIds.ToList(),
            TrackedFrom = goal.TrackedFrom,
            Direction = Enum.Parse<SavingsDirection>(goal.Direction.ToString()),
            CoversNothing = goal.CoversNothing,
            ReachedBy = progress.ReachedBy,
            NeededPerMonth = progress.NeededPerMonth,
            OnTrack = progress.OnTrack,
            SharedBy = sharedBy,
            CanChange = canChange,
            TagNames = tagNames ?? [],
            BelongsToHouseholdMemberId = goal.BelongsToHouseholdMemberId,
            IsInView = isInView
        };

    public static DomainSavingsGoalSource ToDomain(SavingsGoalSource source) =>
        Enum.Parse<DomainSavingsGoalSource>(source.ToString());

    public static DomainSavingsDirection ToDomain(SavingsDirection direction) =>
        Enum.Parse<DomainSavingsDirection>(direction.ToString());
}
